<#
.SYNOPSIS
Clean full reload of a running Buildkit Play: stops Play, compiles everything, starts Play again.
.DESCRIPTION
Does nothing when Play already runs the code on disk. Never restarts the editor. A Play that a person started is
left alone with a warning, and unsaved scene work stops it before anything is touched.
A script that already holds the editor's lock calls Restart-HarnessPlay from tools/Harness.ps1 instead.
.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Reload.ps1
#>
param( [ValidateSet( 1, 2 )] [int] $Editor = 1 )

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Harness.ps1' )
Enter-Harness 'reload' -Editor $Editor
try {
	Confirm-HarnessEditor
	if ( -not ( Invoke-HarnessTool 'editor_status' | ConvertFrom-Json ).IsPlaying ) { Write-Host 'Play is not running.'; exit 0 }
	if ( -not ( Restart-HarnessPlay ) ) { exit 1 }
}
finally { Exit-Harness }
