# SPDX-License-Identifier: Apache-2.0
# Copyright (C) 2026 ArchCracker contributors
#
# Verify downloaded source packages and an extracted install tree against
# third_party/manifest.json. No network access is performed by this script.

param(
    [string]$Manifest = "third_party/manifest.json",
    [string]$SourceDirectory,
    [string]$InstallDirectory
)

$ErrorActionPreference = 'Stop'

function Get-Sha256([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "missing file: $Path"
    }
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Resolve-SafePath([string]$Root, [string]$Relative) {
    if ([System.IO.Path]::IsPathRooted($Relative)) {
        throw "absolute path is not allowed: $Relative"
    }
    $normalized = [System.IO.Path]::GetFullPath((Join-Path $Root $Relative))
    $rootFull = [System.IO.Path]::GetFullPath($Root).TrimEnd([System.IO.Path]::DirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
    if (-not $normalized.StartsWith($rootFull, [StringComparison]::Ordinal)) {
        throw "path escapes root: $Relative"
    }
    return $normalized
}

if (-not (Test-Path -LiteralPath $Manifest -PathType Leaf)) {
    throw "manifest not found: $Manifest"
}

$manifestText = Get-Content -LiteralPath $Manifest -Raw -Encoding UTF8
$doc = $manifestText | ConvertFrom-Json

if ($doc.schema -ne 'acx.third-party.manifest/v1') {
    throw "unsupported manifest schema: $($doc.schema)"
}
if ($doc.policy.runtime_download -ne $false -or $doc.policy.binary_files_in_repository -ne $false) {
    throw "manifest policy does not forbid downloads or committed binaries"
}

$failures = [System.Collections.Generic.List[string]]::new()
$checkedPackages = 0
$checkedFiles = 0

if ($SourceDirectory) {
    foreach ($component in $doc.components) {
        $packagePath = Join-Path $SourceDirectory $component.source.file_name
        try {
            $actual = Get-Sha256 $packagePath
            if ($actual -ne $component.source.sha256) {
                $failures.Add("PACKAGE_HASH $($component.id): expected $($component.source.sha256), got $actual")
            } else {
                $checkedPackages++
                Write-Host "PASS package $($component.id): $($component.source.file_name)"
            }
        } catch {
            $failures.Add("PACKAGE_MISSING $($component.id): $($_.Exception.Message)")
        }
    }
}

if ($InstallDirectory) {
    foreach ($component in $doc.components) {
        foreach ($file in $component.install.files) {
            $path = Resolve-SafePath $InstallDirectory $file.target
            try {
                $actual = Get-Sha256 $path
                if ($actual -ne $file.sha256) {
                    $failures.Add("FILE_HASH $($file.target): expected $($file.sha256), got $actual")
                } else {
                    $checkedFiles++
                    Write-Host "PASS file $($file.target)"
                }
            } catch {
                $failures.Add("FILE_MISSING $($file.target): $($_.Exception.Message)")
            }
        }
    }

    foreach ($forbidden in $doc.forbidden_paths) {
        $path = Resolve-SafePath $InstallDirectory $forbidden
        if (Test-Path -LiteralPath $path) {
            $failures.Add("FORBIDDEN_PRESENT $forbidden")
        } else {
            Write-Host "PASS forbidden absent $forbidden"
        }
    }
}

if (-not $SourceDirectory -and -not $InstallDirectory) {
    Write-Host "PASS manifest schema only; pass -SourceDirectory and/or -InstallDirectory for full verification"
}

if ($failures.Count -gt 0) {
    foreach ($failure in $failures) {
        Write-Error $failure
    }
    throw "third-party verification failed: $($failures.Count) problem(s)"
}

Write-Host "PASS third-party verification: packages=$checkedPackages files=$checkedFiles"
