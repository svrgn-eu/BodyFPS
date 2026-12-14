<#
.SYNOPSIS
    Non-interactive PowerShell wrapper for the BodyFPS 4-tier E2E verification suite.
.DESCRIPTION
    Forwards all CLI arguments to helpers/e2e/run_e2e.py and propagates $LASTEXITCODE.
#>
[CmdletBinding()]
param(
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$ForwardArgs
)

$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RunnerPy = Join-Path $ScriptDir "run_e2e.py"

& python -B $RunnerPy @ForwardArgs
exit $LASTEXITCODE
