#Requires -Version 7.0

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$hook = Join-Path $PSScriptRoot 'codex_activator.ps1'

function Invoke-TestHook($command, $cwd = $root, $shell = $null, $remote = $false) {
    $event = @{
        hook_event_name = 'PreToolUse'
        tool_name = 'Bash'
        cwd = $cwd
        tool_target_is_remote = $remote
        tool_input = @{command = $command; shell = $shell; workdir = $cwd; timeout_ms = 1234}
    } | ConvertTo-Json -Depth 10 -Compress
    $output = $event | & pwsh -NoProfile -NonInteractive -File $hook
    if ($LASTEXITCODE -ne 0) {
        throw "Hook failed for: $command"
    }
    if ($output) {
        return $output | ConvertFrom-Json -AsHashtable
    }
}

foreach ($command in @('dotnet-counters --version', 'dotnet-trace.exe --help', 'dotnet-stack --version', 'dotnet-symbol -h', 'glslc --version', 'spirv-val --version', 'dotnet build', 'dotnet-trace collect --process-id 123', 'glslc --version; Get-Date', './activator.ps1 && glslc --version')) {
    $result = Invoke-TestHook $command
    $specific = $result['hookSpecificOutput']
    $updated = $specific['updatedInput']
    $expected = "& '$((Join-Path $root 'activator.ps1').Replace("'", "''"))' 6>`$null`n$command"
    if ($specific['permissionDecision'] -ne 'allow' -or $updated['command'] -cne $expected -or $updated['workdir'] -cne $root -or $updated['timeout_ms'] -ne 1234) {
        throw "Unexpected rewrite: $command"
    }
    Write-Host "Passed: $command"
}

if (Invoke-TestHook ' ') {
    throw 'Hook rewrote an empty command.'
}
if ((Invoke-TestHook 'glslc --version' ([IO.Path]::GetTempPath())) -or (Invoke-TestHook 'glslc --version' $root 'bash') -or (Invoke-TestHook 'glslc --version' $root 'pwsh' $true)) {
    throw 'Hook rewrote an out-of-scope command.'
}

$nested = Join-Path $root 'scripts'
if (-not (Invoke-TestHook 'glslc --version' $nested 'pwsh')) {
    throw 'Hook failed to rewrite a command in a repository subdirectory.'
}
Write-Host 'Passed: out-of-scope and empty commands are untouched.'

$probe = '(Get-Command glslc -CommandType Application | Select-Object -First 1).Source; exit 7'
$rewritten = (Invoke-TestHook $probe)['hookSpecificOutput']['updatedInput']['command']
$output = @(& pwsh -NoProfile -NonInteractive -Command $rewritten)
if ($LASTEXITCODE -ne 7 -or $output.Count -ne 1 -or -not $output[0].StartsWith((Join-Path $root 'deps/.installed'), [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Rewritten command did not preserve tool resolution, output, or exit code.'
}
Write-Host 'Passed: rewritten command resolves local tool and preserves exit code and output.'
Write-Host 'All Codex hook checks passed.'
exit 0
