#Requires -Version 7.0

$ErrorActionPreference = 'Stop'

# Codex adapter: activate the repository environment in the tool's own shell.
$event = [Console]::In.ReadToEnd() | ConvertFrom-Json -AsHashtable
if (-not $IsWindows -or $event['hook_event_name'] -ne 'PreToolUse' -or $event['tool_name'] -ne 'Bash' -or $event['tool_target_is_remote']) {
    return
}

$arguments = $event['tool_input']
$command = $arguments['command']
if ($command -isnot [string] -or [string]::IsNullOrWhiteSpace($command)) {
    return
}

# An explicitly selected non-PowerShell shell must not receive PowerShell syntax.
$shell = $arguments['shell']
if ($shell -and [IO.Path]::GetFileNameWithoutExtension($shell) -ne 'pwsh') {
    return
}

$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$prefix = [IO.Path]::TrimEndingDirectorySeparator($root) + [IO.Path]::DirectorySeparatorChar
$cwd = [IO.Path]::GetFullPath($event['cwd'])
if (-not ($cwd + [IO.Path]::DirectorySeparatorChar).StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
    return
}

# Preserve all other tool arguments and the original command. The absolute path
# also works when Codex runs the command in a repository subdirectory.
$activator = (Join-Path $root 'activator.ps1').Replace("'", "''")
$arguments['command'] = "& '$activator' 6>`$null`n$command"
@{
    hookSpecificOutput = @{
        hookEventName = 'PreToolUse'
        permissionDecision = 'allow'
        updatedInput = $arguments
    }
} | ConvertTo-Json -Depth 20 -Compress
