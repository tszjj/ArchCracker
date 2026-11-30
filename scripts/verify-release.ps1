# SPDX-License-Identifier: Apache-2.0
# Copyright (C) 2026 ArchCracker contributors
#
# Verify a staged release artifact against its manifest. No network access.

param(
    [ValidateSet('msvc', 'gnu')]
    [string]$Toolchain = 'msvc',
    [string]$OutputRoot = 'artifacts/release'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repo = Split-Path -Parent $PSScriptRoot
$releaseRoot = Join-Path $repo $OutputRoot
$stage = Join-Path $releaseRoot $Toolchain
$manifestPath = Join-Path $stage 'release-manifest.json'

function Get-Sha256([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Get-RelativePath([string]$Root, [string]$Path) {
    $prefix = [System.IO.Path]::GetFullPath($Root).TrimEnd('\') + '\'
    $full = [System.IO.Path]::GetFullPath($Path)
    if (-not $full.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "path is outside root: $Path"
    }
    return $full.Substring($prefix.Length).Replace('\', '/')
}

if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
    throw "manifest not found: $manifestPath"
}

$manifestText = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8
$manifest = $manifestText | ConvertFrom-Json
if ($manifest.schema -ne 'acx.release-manifest/v1') {
    throw "unsupported schema: $($manifest.schema)"
}
if ($manifest.toolchain -ne $Toolchain) {
    throw "manifest toolchain is $($manifest.toolchain), expected $Toolchain"
}
if ([string]::IsNullOrWhiteSpace([string]$manifest.commit) -or
    [string]::IsNullOrWhiteSpace([string]$manifest.build_id)) {
    throw 'manifest is missing commit or build_id'
}

$failures = [System.Collections.Generic.List[string]]::new()
$expectedPublish = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$expectedSymbols = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)

foreach ($record in $manifest.files) {
    [void]$expectedPublish.Add($record.path)
    $path = Join-Path (Join-Path $stage 'publish') $record.path.Replace('/', [System.IO.Path]::DirectorySeparatorChar)
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        $failures.Add("FILE_MISSING $($record.path)")
        continue
    }
    $item = Get-Item -LiteralPath $path
    if ($item.Length -ne [long]$record.bytes) {
        $failures.Add("FILE_SIZE $($record.path): expected $($record.bytes), got $($item.Length)")
    }
    $actual = Get-Sha256 $path
    if ($actual -ne [string]$record.sha256) {
        $failures.Add("FILE_HASH $($record.path): expected $($record.sha256), got $actual")
    }
}

foreach ($record in $manifest.symbol_files) {
    [void]$expectedSymbols.Add($record.path)
    $path = Join-Path (Join-Path $stage 'symbols') $record.path.Replace('/', [System.IO.Path]::DirectorySeparatorChar)
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        $failures.Add("SYMBOL_MISSING $($record.path)")
        continue
    }
    $item = Get-Item -LiteralPath $path
    if ($item.Length -ne [long]$record.bytes) {
        $failures.Add("SYMBOL_SIZE $($record.path): expected $($record.bytes), got $($item.Length)")
    }
    $actual = Get-Sha256 $path
    if ($actual -ne [string]$record.sha256) {
        $failures.Add("SYMBOL_HASH $($record.path): expected $($record.sha256), got $actual")
    }
}

$publishRoot = Join-Path $stage 'publish'
$symbolsRoot = Join-Path $stage 'symbols'
$actualPublish = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
Get-ChildItem -LiteralPath $publishRoot -Recurse -File | ForEach-Object {
    $relative = Get-RelativePath $publishRoot $_.FullName
    [void]$actualPublish.Add($relative)
    if (-not $expectedPublish.Contains($relative)) {
        $failures.Add("UNLISTED_FILE $relative")
    }
    if ($relative -match '(?i)\.(zip|rar|7z|dict|pot|potfile|key|pem|p12|pfx|snk)$' -or
        $relative -match '(?i)(^|/)acx-test-tmp(/|$)' -or
        $relative -match '(?i)(^|/)corpus(/|$)' -or
        $relative -match '(?i)\.pdb$') {
        $failures.Add("FORBIDDEN_FILE $relative")
    }
}
foreach ($relative in $expectedPublish) {
    if (-not $actualPublish.Contains($relative)) {
        $failures.Add("LISTED_FILE_MISSING $relative")
    }
}

$actualSymbols = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
Get-ChildItem -LiteralPath $symbolsRoot -Recurse -File | ForEach-Object {
    $relative = Get-RelativePath $symbolsRoot $_.FullName
    [void]$actualSymbols.Add($relative)
    if (-not $expectedSymbols.Contains($relative)) {
        $failures.Add("UNLISTED_SYMBOL $relative")
    }
}
foreach ($relative in $expectedSymbols) {
    if (-not $actualSymbols.Contains($relative)) {
        $failures.Add("LISTED_SYMBOL_MISSING $relative")
    }
}

$publishCli = Join-Path $publishRoot 'cli/acx.exe'
$symbolCli = Join-Path $symbolsRoot 'cli/acx.exe'
$publishDll = Join-Path $publishRoot 'ffi/acx.dll'
$symbolDll = Join-Path $symbolsRoot 'ffi/acx.dll'
if ($Toolchain -eq 'gnu') {
    if ((Get-Item -LiteralPath $publishCli).Length -ge (Get-Item -LiteralPath $symbolCli).Length) {
        $failures.Add('STRIP_CHECK acx.exe publish copy is not smaller than symbol copy')
    }
    if ((Get-Item -LiteralPath $publishDll).Length -ge (Get-Item -LiteralPath $symbolDll).Length) {
        $failures.Add('STRIP_CHECK acx.dll publish copy is not smaller than symbol copy')
    }
} else {
    $pdbFiles = @(Get-ChildItem -LiteralPath (Join-Path $symbolsRoot 'pdb') -Filter '*.pdb' -File -ErrorAction SilentlyContinue)
    if ($pdbFiles.Count -eq 0) {
        $failures.Add('SYMBOL_CHECK MSVC release has no PDB in symbols artifact')
    }
    if ([string]$manifest.strip.publish -ne 'debug symbols removed') {
        $failures.Add('STRIP_CHECK manifest does not record debug symbol removal')
    }
}

if ($failures.Count -gt 0) {
    foreach ($failure in $failures) {
        Write-Error $failure
    }
    throw "release verification failed: $($failures.Count) problem(s)"
}

Write-Host "PASS release verification: $Toolchain"
Write-Host "PASS files=$($manifest.files.Count) symbols=$($manifest.symbol_files.Count)"
Write-Host "PASS build_id=$($manifest.build_id) commit=$($manifest.commit)"
