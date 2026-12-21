#Requires -Version 7.0

$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'activate.ps1'
$shortcut = Join-Path $PSScriptRoot '../../activator.ps1'
$names = @('PATH', 'VULKAN_SDK', 'VK_LAYER_PATH', 'NUGET_PACKAGES', 'SKALD_ACTIVE_ROOT')
$original = @{}
foreach ($name in $names) {
    $original[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
}

function Assert-That($condition, $message) {
    if (-not $condition) {
        throw $message
    }
}

function New-Fixture($root, $version) {
    $scripts = Join-Path $root 'scripts/powershell'
    $deps = Join-Path $root 'deps'
    $bin = Join-Path $deps '.installed/sdk/vulkan/1.2.3.4/Bin'
    $tool = Join-Path $deps ".installed/tools/dotnet/fixture-tool/$version"
    New-Item -ItemType Directory -Path $scripts, $bin, $tool -Force | Out-Null
    Copy-Item -LiteralPath $source -Destination $scripts
    Copy-Item -LiteralPath $shortcut -Destination $root
    $config = @{
        vulkanSdk = @{
            version = '1.2.3.4'
            platforms = @{'win-x64' = @{validation = @{files = @('Bin/probe.exe')}}}
        }
        dotnetTools = @{'fixture-tool' = @{version = $version; validation = @{files = @('fixture-tool.exe')}}}
    }
    $config | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $deps 'config.json')
    Set-Content -LiteralPath (Join-Path $bin 'probe.exe') -Value 'inert fixture'
    Set-Content -LiteralPath (Join-Path $tool 'fixture-tool.exe') -Value 'inert fixture'
    Set-Content -LiteralPath (Join-Path (Split-Path $bin) '.skald-install.json') -Value '{}'
    Set-Content -LiteralPath (Join-Path $tool '.skald-install.json') -Value '{}'
}

$temporary = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$testRoot = Join-Path $temporary "skald-activation-test-$([guid]::NewGuid().ToString('N'))"
try {
    $first = Join-Path $testRoot 'first checkout'
    $second = Join-Path $testRoot 'second checkout'
    New-Fixture $first '1.0.0'
    New-Fixture $second '2.0.0'
    $firstScript = Join-Path $first 'activator.ps1'
    $secondScript = Join-Path $second 'activator.ps1'
    $env:PATH = $original['PATH']
    $env:SKALD_ACTIVE_ROOT = $null

    & $firstScript
    $firstPath = $env:PATH
    $firstBin = Join-Path $first 'deps/.installed/sdk/vulkan/1.2.3.4/Bin'
    $firstTool = Join-Path $first 'deps/.installed/tools/dotnet/fixture-tool/1.0.0'
    Assert-That (($env:PATH -split ';')[0] -ceq $firstBin) 'SDK must precede inherited PATH entries.'
    Assert-That (($env:PATH -split ';')[1] -ceq $firstTool) 'Tool directory must come from the configured version.'
    Assert-That ($env:VK_LAYER_PATH -ceq $firstBin) 'Unexpected layer path.'
    Assert-That ($env:NUGET_PACKAGES -ceq (Join-Path $first 'deps/.installed/nuget/packages')) 'Unexpected NuGet package path.'
    & $firstScript
    Assert-That ($env:PATH -ceq $firstPath) 'Repeated activation changed PATH.'
    Write-Host 'Passed: initial and repeated activation'

    & $secondScript
    Assert-That (-not ($env:PATH -split ';' | Where-Object { $_.StartsWith($first, [StringComparison]::OrdinalIgnoreCase) })) 'Previous checkout remains on PATH.'
    Assert-That ($env:SKALD_ACTIVE_ROOT -ceq $second) 'Active checkout was not updated.'
    Write-Host 'Passed: switching checkouts'

    New-Fixture $second '3.0.0'
    & $secondScript
    Assert-That (-not ($env:PATH -split ';' | Where-Object { $_ -like '*fixture-tool\2.0.0' })) 'Previous version remains on PATH.'
    Assert-That (($env:PATH -split ';')[1] -ceq (Join-Path $second 'deps/.installed/tools/dotnet/fixture-tool/3.0.0')) 'Updated version not selected.'
    Write-Host 'Passed: switching versions'

    $beforeFailure = @{}
    foreach ($name in $names) {
        $beforeFailure[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
    }
    Remove-Item -LiteralPath (Join-Path $second 'deps/.installed/tools/dotnet/fixture-tool/3.0.0/fixture-tool.exe')
    $failed = $false
    $continued = $false
    try {
        & $secondScript && ($continued = $true)
    } catch {
        $failed = $_.Exception.Message -like 'Missing required dependency file:*'
    }
    Assert-That ($failed -and -not $continued) 'Missing dependency did not stop activation.'
    foreach ($name in $names) {
        Assert-That ([Environment]::GetEnvironmentVariable($name, 'Process') -ceq $beforeFailure[$name]) "Failed activation changed $name."
    }
    Write-Host 'Passed: missing file prevents activation without environment changes'
} finally {
    foreach ($name in $names) {
        [Environment]::SetEnvironmentVariable($name, $original[$name], 'Process')
    }
    if (Test-Path -LiteralPath $testRoot) {
        $resolved = (Resolve-Path -LiteralPath $testRoot).Path
        if ((Split-Path $resolved -Parent) -ceq [IO.Path]::TrimEndingDirectorySeparator($temporary) -and (Split-Path $resolved -Leaf) -like 'skald-activation-test-*') {
            Remove-Item -LiteralPath $resolved -Recurse
        }
    }
}

Write-Host 'All isolated activation checks passed.'
