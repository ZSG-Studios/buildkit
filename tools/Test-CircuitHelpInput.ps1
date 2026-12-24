<#
.SYNOPSIS
Drives the Circuit guide in Buildkit Play with engine keyboard and mouse events.

.DESCRIPTION
Test scripts in the editor cannot send input, so this runs tools/CircuitHelpInput.cs through run_csharp.
Exit code 0 only when every check passed. -Break disables the guide-key driver and must fail.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test-CircuitHelpInput.ps1
#>
param( [switch] $Break, [switch] $Held )

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Harness.ps1' )

if ( -not $Held ) { Enter-Harness 'test:circuit-help-input' }
$startedPlay = $false
try {
	Confirm-HarnessEditor
	if ( -not ( Invoke-HarnessTool 'editor_status' | ConvertFrom-Json ).IsPlaying ) {
		Invoke-HarnessTool 'play_start' | Out-Null
		$startedPlay = $true
		Start-Sleep -Seconds 15
	}
	$cursor = Get-HarnessConsoleCursor
	$report = Invoke-HarnessScript ( Join-Path $PSScriptRoot 'CircuitHelpInput.cs' ) @{ BREAK = $( if ( $Break ) { 'true' } else { 'false' } ) }
	$report.passed | ForEach-Object { Write-Host "PASS circuit help: $_" }
	$report.failed | ForEach-Object { Write-Host "FAIL circuit help: $_" }
	# A driver that throws on the key press only shows in the console.
	$errors = @( Get-HarnessConsoleProblems $cursor | Where-Object { $_ -match 'CircuitHelp|is unavailable' } )
	$errors | ForEach-Object { Write-Host "FAIL circuit help: console: $_" }
	$failed = @( $report.failed ).Count + $errors.Count
}
finally {
	if ( $startedPlay ) { Invoke-HarnessTool 'play_stop' | Out-Null }
	if ( -not $Held ) { Exit-Harness }
}
exit $( if ( $failed ) { 1 } else { 0 } )
