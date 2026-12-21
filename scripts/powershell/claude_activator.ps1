#Requires -Version 7.0

$ErrorActionPreference = 'Stop'

# Claude Code adapter: activate the repository environment in the tool's own shell.
$event = [Console]::In.ReadToEnd() | ConvertFrom-Json -AsHashtable
if (-not $IsWindows -or $event['hook_event_name'] -ne 'PreToolUse' -or $event['tool_name'] -ne 'PowerShell') {
    return
}

$arguments = $event['tool_input']
$command = $arguments['command']
if ($command -isnot [string] -or [string]::IsNullOrWhiteSpace($command)) {
    return
}

$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$prefix = [IO.Path]::TrimEndingDirectorySeparator($root) + [IO.Path]::DirectorySeparatorChar
$cwd = [IO.Path]::GetFullPath($event['cwd'])
if (-not ($cwd + [IO.Path]::DirectorySeparatorChar).StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
    return
}

# Preserve all other tool arguments and the original command. Return no
# permission decision so Claude Code evaluates the rewritten command normally.
$activator = (Join-Path $root 'activator.ps1').Replace("'", "''")
$arguments['command'] = "& '$activator' 6>`$null`n$command"
@{
    hookSpecificOutput = @{
        hookEventName = 'PreToolUse'
        updatedInput = $arguments
    }
} | ConvertTo-Json -Depth 20 -Compress
