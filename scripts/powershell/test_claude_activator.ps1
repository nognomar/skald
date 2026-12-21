#Requires -Version 7.0

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$hook = Join-Path $PSScriptRoot 'claude_activator.ps1'

function Invoke-TestHook($command, $cwd = $root, $tool = 'PowerShell', $eventName = 'PreToolUse') {
    $event = @{
        hook_event_name = $eventName
        tool_name = $tool
        cwd = $cwd
        tool_input = @{command = $command; description = 'fixture'; timeout = 1234; run_in_background = $false}
    } | ConvertTo-Json -Depth 10 -Compress
    $output = $event | & pwsh -NoProfile -NonInteractive -File $hook
    if ($LASTEXITCODE -ne 0) {
        throw "Hook failed for: $command"
    }
    if ($output) {
        return $output | ConvertFrom-Json -AsHashtable
    }
}

foreach ($command in @('glslc --version', 'dotnet build', 'dotnet-trace collect --process-id 123', 'glslc --version; Get-Date', './activator.ps1 && glslc --version')) {
    $result = Invoke-TestHook $command
    $specific = $result['hookSpecificOutput']
    $updated = $specific['updatedInput']
    $expected = "& '$((Join-Path $root 'activator.ps1').Replace("'", "''"))' 6>`$null`n$command"
    if ($specific.ContainsKey('permissionDecision') -or $updated['command'] -cne $expected -or $updated['description'] -cne 'fixture' -or $updated['timeout'] -ne 1234 -or $updated['run_in_background'] -ne $false) {
        throw "Unexpected rewrite: $command"
    }
    Write-Host "Passed: $command"
}

if (Invoke-TestHook ' ') {
    throw 'Hook rewrote an empty command.'
}
if ((Invoke-TestHook 'glslc --version' ([IO.Path]::GetTempPath())) -or (Invoke-TestHook 'glslc --version' "$root-sibling") -or (Invoke-TestHook 'glslc --version' $root 'Bash') -or (Invoke-TestHook 'glslc --version' $root 'PowerShell' 'PostToolUse')) {
    throw 'Hook rewrote an out-of-scope command.'
}

$nested = Join-Path $root 'scripts'
if (-not (Invoke-TestHook 'glslc --version' $nested)) {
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
Write-Host 'All Claude Code hook checks passed.'
exit 0
