<#
.SYNOPSIS
Run the edge scenarios on the saved, stopped Buildkit Play editor.
.EXAMPLE
pwsh -NoProfile -File tools/Test-Edges.ps1
#>
param( [switch] $Again )
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Harness.ps1' )
$folder = Join-Path $PSScriptRoot 'Edges'
$started = $false
$edited = @()
$issues = [System.Collections.Generic.List[string]]::new()
Enter-Harness 'edge tests'
try {
	Confirm-HarnessEditor
	$status = Invoke-HarnessTool 'editor_status' | ConvertFrom-Json
	if ( $status.ActiveScene -ne 'testing_scene' -or $status.SceneHasUnsavedChanges -or $status.IsPlaying ) {
		throw 'Requires the saved, stopped testing_scene.'
	}
	$compile = Invoke-HarnessTool 'compile_status' | ConvertFrom-Json
	if ( $status.IsCompiling -or !$status.LastCompileSucceeded -or $compile.IsBuilding -or
		($compile.Compilers | Where-Object { !$_.Success -or $_.Errors -or $_.IsBuilding }) ) {
		throw 'Requires a successful, completed build.'
	}
	$broken = @( Update-HarnessScripts )
	if ( $broken.Count ) { throw "The scripts do not compile: $( $broken -join ' | ' )" }
	$cursor = Get-HarnessConsoleCursor
	Invoke-HarnessTool 'play_start' | Out-Null
	$started = $true
	Start-Sleep -Seconds 15
	$result = Invoke-HarnessScript ( Join-Path $folder 'Run.cs' ) @{ PID = $script:HarnessEditorId; FOLDER = $folder }
	$edited = @( Get-HarnessChangedScripts )
	if ( $result.error ) { throw $result.error }
	$rows = @( $result.rows )
	if ( $rows.Count -ne 23 ) { throw "Expected 23 results, received $( $rows.Count )." }
	foreach ( $row in $rows ) {
		if ( $row -notmatch '^\w+ PASS .+' ) { $issues.Add( "Missing or unsuccessful result: $row" ) }
		Write-Host $row
	}
}
catch { $issues.Add( $_.Exception.Message ) }
finally {
	try {
		if ( $started ) {
			Invoke-HarnessTool 'play_stop' | Out-Null
			$after = Invoke-HarnessTool 'editor_status' | ConvertFrom-Json
			if ( $after.IsPlaying -or $after.SceneHasUnsavedChanges ) { throw 'Play cleanup incomplete.' }
			$problems = @( Get-HarnessConsoleProblems $cursor )
			if ( $problems.Count ) { $issues.Add( $problems -join [Environment]::NewLine ) }
		}
	}
	finally { Exit-Harness }
}
if ( $edited.Count ) {
	Write-Host "NO RESULT: scripts changed during the run: $( $edited -join ', ' )"
	if ( $Again ) { throw 'They changed again in the second run. Run it once nobody is saving scripts.' }
	Write-Host 'Starting over once with the new code.'
	& $PSCommandPath -Again
	return
}
if ( $issues.Count ) { throw ( $issues -join [Environment]::NewLine ) }
Write-Host '23 passed, 0 failed. Play stopped.'
