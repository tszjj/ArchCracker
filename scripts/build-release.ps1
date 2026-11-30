# SPDX-License-Identifier: Apache-2.0
# Copyright (C) 2026 ArchCracker contributors
#
# Build and stage Windows release artifacts. Publish copies are stripped;
# unstripped binaries and PDB files are kept in a separate symbols artifact.

param(
    [ValidateSet('msvc', 'gnu')]
    [string]$Toolchain = 'msvc',
    [string]$Target = 'x86_64-pc-windows-msvc',
    [string]$OutputRoot = 'artifacts/release',
    [string]$BuildId,
    [switch]$SkipGui
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repo = Split-Path -Parent $PSScriptRoot
$releaseRoot = Join-Path $repo $OutputRoot
$stage = Join-Path $releaseRoot $Toolchain
$publish = Join-Path $stage 'publish'
$symbols = Join-Path $stage 'symbols'

foreach ($path in @($publish, $symbols)) {
    if (Test-Path -LiteralPath $path) {
        Remove-Item -LiteralPath $path -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $path | Out-Null
}

function Get-ScriptTool([string[]]$Names) {
    foreach ($name in $Names) {
        $command = Get-Command $name -ErrorAction SilentlyContinue
        if ($command) {
            return $command.Source
        }
    }
    return $null
}

function Assert-File([string]$Path, [string]$Label) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "$Label not found: $Path"
    }
}

function Get-Sha256([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Copy-Into([string]$Source, [string]$DestinationDirectory, [string]$Name) {
    Assert-File $Source $Name
    New-Item -ItemType Directory -Force -Path $DestinationDirectory | Out-Null
    Copy-Item -LiteralPath $Source -Destination (Join-Path $DestinationDirectory $Name) -Force
}

function Get-RelativePath([string]$Root, [string]$Path) {
    $prefix = [System.IO.Path]::GetFullPath($Root).TrimEnd('\') + '\'
    $full = [System.IO.Path]::GetFullPath($Path)
    if (-not $full.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "path is outside root: $Path"
    }
    return $full.Substring($prefix.Length).Replace('\', '/')
}

function Add-FileRecord([System.Collections.Generic.List[object]]$Records, [string]$Path, [string]$Root, [string]$Role) {
    $relative = Get-RelativePath $Root $Path
    $item = Get-Item -LiteralPath $Path
    $Records.Add([ordered]@{
        path = $relative
        role = $Role
        bytes = $item.Length
        sha256 = Get-Sha256 $Path
    })
}

$rustcPath = Get-ScriptTool @('rustc')
$cargoPath = Get-ScriptTool @('cargo')
$dotnetPath = Get-ScriptTool @('dotnet')
if (-not $rustcPath -or -not $cargoPath) {
    throw 'rustc/cargo not found; load scripts/env.ps1 or use a Rust-enabled shell'
}

$commit = (git -C $repo rev-parse HEAD).Trim()
$shortCommit = $commit.Substring(0, [Math]::Min(12, $commit.Length))
if (-not $BuildId) {
    $timestamp = (Get-Date).ToUniversalTime().ToString('yyyyMMddTHHmmssZ')
    $BuildId = "$shortCommit-$Toolchain-$timestamp"
}
$env:ACX_BUILD_ID = $BuildId

Write-Host "== build core release ($Toolchain / $Target) =="
$coreDir = Join-Path $repo 'core'
$originalLocation = Get-Location
try {
    Set-Location -LiteralPath $coreDir
    $coreArgs = @('build', '--workspace', '--release', '--locked', '--target', $Target)
    & $cargoPath @coreArgs
    if ($LASTEXITCODE -ne 0) {
        throw "cargo build failed with exit $LASTEXITCODE"
    }
}
finally {
    Set-Location -LiteralPath $originalLocation
}

$targetRoot = Join-Path $coreDir 'target'
$targetOutput = Join-Path $targetRoot $Target
$targetDir = Join-Path $targetOutput 'release'
$cliExe = Join-Path $targetDir 'acx.exe'
$ffiDll = Join-Path $targetDir 'acx.dll'
$ffiHeader = Join-Path $coreDir 'crates/acx-ffi/include/acx.h'
Assert-File $cliExe 'acx.exe'
Assert-File $ffiDll 'acx.dll'
Assert-File $ffiHeader 'acx.h'

Copy-Into $cliExe (Join-Path $publish 'cli') 'acx.exe'
Copy-Into $ffiDll (Join-Path $publish 'ffi') 'acx.dll'
Copy-Into $ffiHeader (Join-Path $publish 'ffi') 'acx.h'
Copy-Into $cliExe (Join-Path $symbols 'cli') 'acx.exe'
Copy-Into $ffiDll (Join-Path $symbols 'ffi') 'acx.dll'

$stripTool = Get-ScriptTool @('llvm-strip', 'strip')
if (-not $stripTool) {
    $sysroot = (& $rustcPath --print sysroot).Trim()
    $candidates = @(
        (Join-Path $sysroot ('lib/rustlib/{0}/bin/llvm-strip.exe' -f $Target)),
        (Join-Path $sysroot ('lib/rustlib/{0}/bin/llvm-strip' -f $Target)),
        (Join-Path $sysroot 'bin/llvm-strip.exe'),
        (Join-Path $sysroot 'bin/llvm-strip')
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) {
            $stripTool = $candidate
            break
        }
    }
}
if (-not $stripTool) {
    throw 'llvm-strip or strip not found; install llvm-tools-preview or a GNU strip tool'
}
foreach ($relative in @('cli/acx.exe', 'ffi/acx.dll')) {
    $path = Join-Path $publish $relative.Replace('/', [System.IO.Path]::DirectorySeparatorChar)
    & $stripTool '--strip-debug' '--strip-unneeded' $path
    if ($LASTEXITCODE -ne 0) {
        throw "strip failed for $relative with exit $LASTEXITCODE"
    }
}

$beforeCli = (Get-Item -LiteralPath (Join-Path $symbols 'cli/acx.exe')).Length
$afterCli = (Get-Item -LiteralPath (Join-Path $publish 'cli/acx.exe')).Length
$beforeDll = (Get-Item -LiteralPath (Join-Path $symbols 'ffi/acx.dll')).Length
$afterDll = (Get-Item -LiteralPath (Join-Path $publish 'ffi/acx.dll')).Length

Get-ChildItem -LiteralPath $targetDir -Filter '*.pdb' -File -ErrorAction SilentlyContinue | ForEach-Object {
    Copy-Into $_.FullName (Join-Path $symbols 'pdb') $_.Name
}

$guiIncluded = $false
if (-not $SkipGui) {
    if (-not $dotnetPath) {
        throw 'dotnet not found; load scripts/env.ps1 or use a .NET-enabled shell'
    }
    Write-Host '== publish GUI release =='
    $guiPublish = Join-Path $publish 'gui'
    $project = Join-Path $repo 'frontends/desktop/src/ArchCracker.Desktop/ArchCracker.Desktop.csproj'
    & $dotnetPath publish $project -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:DebugType=None -p:InformationalVersion=$BuildId -o $guiPublish
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit $LASTEXITCODE"
    }
    Copy-Into $ffiDll $guiPublish 'acx.dll'
    Get-ChildItem -LiteralPath $guiPublish -Recurse -Filter '*.pdb' -File | ForEach-Object {
        $name = $_.Name
        Copy-Into $_.FullName (Join-Path $symbols 'gui') $name
        Remove-Item -LiteralPath $_.FullName -Force
    }
    $guiIncluded = $true
}

$docs = @('LICENSE', 'NOTICE', 'THIRD_PARTY_NOTICES.md', 'README.md', 'docs/licensing.md')
foreach ($relative in $docs) {
    Copy-Into (Join-Path $repo $relative.Replace('/', [System.IO.Path]::DirectorySeparatorChar)) `
        (Join-Path $publish 'docs') ([System.IO.Path]::GetFileName($relative))
}

$publishFiles = [System.Collections.Generic.List[object]]::new()
Get-ChildItem -LiteralPath $publish -Recurse -File | Sort-Object FullName | ForEach-Object {
    Add-FileRecord $publishFiles $_.FullName $publish 'publish'
}
$symbolFiles = [System.Collections.Generic.List[object]]::new()
Get-ChildItem -LiteralPath $symbols -Recurse -File | Sort-Object FullName | ForEach-Object {
    Add-FileRecord $symbolFiles $_.FullName $symbols 'symbols'
}

$rustcVersion = (& $rustcPath -V).Trim()
$cargoVersion = (& $cargoPath -V).Trim()
$dotnetVersion = if ($dotnetPath) { (& $dotnetPath --version).Trim() } else { 'not-used' }

$manifest = [ordered]@{
    schema = 'acx.release-manifest/v1'
    generated_utc = (Get-Date).ToUniversalTime().ToString('o')
    build_id = $BuildId
    commit = $commit
    platform = 'windows-x64'
    target = $Target
    toolchain = $Toolchain
    profile = 'release'
    panic = 'unwind'
    debug_profile = 'line-tables-only in build tree'
    gui_included = $guiIncluded
    versions = [ordered]@{
        rustc = $rustcVersion
        cargo = $cargoVersion
        dotnet = $dotnetVersion
        product = '0.0.1'
    }
    strip = [ordered]@{
        tool = $stripTool
        publish = 'debug symbols removed'
        symbols = 'unstripped binary copies and PDB files retained separately'
        acx_exe_bytes = [ordered]@{ before = $beforeCli; after = $afterCli }
        acx_dll_bytes = [ordered]@{ before = $beforeDll; after = $afterDll }
    }
    files = @($publishFiles)
    symbol_files = @($symbolFiles)
    excluded_from_publish = @(
        'tests/corpus/**',
        '**/*.zip',
        '**/*.rar',
        '**/*.7z',
        '**/*.dict',
        '**/*.pot',
        '**/*.key',
        '**/acx-test-tmp/**',
        'symbols/**',
        '**/*.pdb'
    )
}

$manifestPath = Join-Path $stage 'release-manifest.json'
$json = $manifest | ConvertTo-Json -Depth 12
[System.IO.File]::WriteAllText($manifestPath, $json, [System.Text.UTF8Encoding]::new($false))

Write-Host "PASS release stage: $stage"
Write-Host "PASS manifest: $manifestPath"
Write-Host "PASS files=$($publishFiles.Count) symbols=$($symbolFiles.Count) gui=$guiIncluded"
