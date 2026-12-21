<#
.SYNOPSIS
Run the edge scenarios on the saved, stopped Buildkit Play editor.
.EXAMPLE
pwsh -NoProfile -File tools/Test-Edges.ps1
#>
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Harness.ps1' )
$folder = Join-Path $PSScriptRoot 'Edges'
$started = $false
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
	$cursor = Get-HarnessConsoleCursor
	Invoke-HarnessTool 'play_start' | Out-Null
	$started = $true
	Start-Sleep -Seconds 15
	$result = Invoke-HarnessScript ( Join-Path $folder 'Run.cs' ) @{ PID = $script:HarnessEditorId; FOLDER = $folder }
	if ( $result.error ) { throw $result.error }
	$rows = @( $result.rows )
	if ( $rows.Count -ne 22 ) { throw "Expected 22 results, received $( $rows.Count )." }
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
if ( $issues.Count ) { throw ( $issues -join [Environment]::NewLine ) }
Write-Host '22 passed, 0 failed. Play stopped.'
