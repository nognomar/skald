#Requires -Version 7.0

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

if (-not $IsWindows -or [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne 'X64') {
    throw 'SKALD environment activation currently supports Windows x64 only.'
}

function Assert-InstalledDependency($directory, $validation) {
    if (-not (Test-Path -LiteralPath (Join-Path $directory '.skald-install.json') -PathType Leaf)) {
        throw "Missing installation receipt: $directory. Ask the owner to run setup."
    }

    $prefix = [IO.Path]::TrimEndingDirectorySeparator($directory) + [IO.Path]::DirectorySeparatorChar
    foreach ($file in $validation['files']) {
        if ([IO.Path]::IsPathRooted($file)) {
            throw "Invalid dependency-relative path: $file"
        }
        $path = [IO.Path]::GetFullPath($file, $directory)
        if (-not $path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Invalid dependency-relative path: $file"
        }
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
            throw "Missing required dependency file: $path. Ask the owner to run setup."
        }
    }
}

$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$installed = Join-Path $root 'deps/.installed'
$config = Get-Content -LiteralPath (Join-Path $root 'deps/config.json') -Raw | ConvertFrom-Json -AsHashtable
$vulkanVersion = $config['vulkanSdk']['version']
if ($vulkanVersion -cnotmatch '^\d+\.\d+\.\d+\.\d+$') {
    throw 'Invalid Vulkan SDK version in deps/config.json.'
}

$sdk = Join-Path $installed "sdk/vulkan/$vulkanVersion"
$sdkBin = Join-Path $sdk 'Bin'
Assert-InstalledDependency $sdk $config['vulkanSdk']['platforms']['win-x64']['validation']
if (-not (Test-Path -LiteralPath $sdkBin -PathType Container)) {
    throw "Missing Vulkan SDK bin directory: $sdkBin"
}

$toolPaths = @($sdkBin)
foreach ($entry in $config['dotnetTools'].GetEnumerator()) {
    $name = $entry.Key
    $version = $entry.Value['version']
    if ($name -cnotmatch '^[a-z0-9]+(?:[.-][a-z0-9]+)*$' -or $version -cnotmatch '^\d+\.\d+\.\d+$') {
        throw "Invalid .NET tool name or version: $name"
    }
    $directory = Join-Path $installed "tools/dotnet/$name/$version"
    Assert-InstalledDependency $directory $entry.Value['validation']
    $toolPaths += $directory
}

# Remove paths previously managed by activation, including another checkout or version.
$managedRoots = @($installed)
if ($env:SKALD_ACTIVE_ROOT) {
    $managedRoots += Join-Path $env:SKALD_ACTIVE_ROOT 'deps/.installed'
}
$managedPrefixes = $managedRoots | ForEach-Object {
    [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($_)) + [IO.Path]::DirectorySeparatorChar
}
$remainingPaths = foreach ($entry in ($env:PATH -split [IO.Path]::PathSeparator)) {
    $normalized = $entry.Trim('"')
    if ([IO.Path]::IsPathFullyQualified($normalized)) {
        $normalized = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($normalized)) + [IO.Path]::DirectorySeparatorChar
        if ($managedPrefixes | Where-Object { $normalized.StartsWith($_, [StringComparison]::OrdinalIgnoreCase) }) {
            continue
        }
    }
    $entry
}

# Publish the environment only after preflight completes; never modify User/Machine scope.
$env:PATH = ($toolPaths + @($remainingPaths)) -join [IO.Path]::PathSeparator
$env:VULKAN_SDK = $sdk
$env:VK_LAYER_PATH = $sdkBin
$env:NUGET_PACKAGES = Join-Path $installed 'nuget/packages'
$env:SKALD_ACTIVE_ROOT = $root
Write-Host "SKALD environment active: $root"
