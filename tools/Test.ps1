<#
.SYNOPSIS
Runs the Buildkit play-mode tests in Buildkit Play.

.DESCRIPTION
Each addon keeps its tests in <addon>/Tests/<Prefix>*Tests.csx (never published). One that names server
types ends in Tests.server.csx, so joining clients are not sent it. A test file
declares `public static class <Name>Tests` with `public static string Run()`, which returns ""
when all its checks pass, or the failures. Use <Prefix>Check (generated from
shared/tests/Check.csx.tmpl) to collect checks.

This script takes the Play lock and runs selected test classes that are already mounted in the editor.
Exit code 0 only when every test passed.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test.ps1 -Only stack -Filter Spawn
#>
param(
	# Addon folders to test, comma separated. Default: all.
	[string] $Only,

	# Run only test classes whose name contains this, or any of these comma separated parts.
	[string] $Filter = '',

	# Also run the integration scale benchmarks (BuildkitScale*). They build thousands of objects
	# and are heavy on the PC, so normal runs leave them out.
	[switch] $Scale,

	# Run the strict crowd alone, once, with 64 simulated owners.
	[switch] $Crowd64,

	# Used by the script itself for the second run, after scripts changed during the first.
	[switch] $Again
)

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Harness.ps1' )

$all = @( 'circuit', 'blueprint', 'stack', 'align', 'access', 'safeguard', 'sign', 'surface', 'integration' )
$selected = @( $all | Where-Object { -not $Only -or ( $Only -split ',' ) -contains $_ } )
if ( $Crowd64 ) {
	if ( $Only -or $Filter -or $Scale ) { throw "Use -Crowd64 alone for strict acceptance." }
	$selected = @( "integration" )
	$Filter = "BuildkitScaleCrowdTests"
}
$failed = 0
$passed = 0
$startedPlay = $false
$edited = @()

Wait-HarnessRoom

Enter-Harness "test:$( $selected -join ',' )" -AnyEditor
try {
	Wait-HarnessRoom
	Confirm-HarnessEditor
	Stop-HarnessLeftoverPlay
	$status = Invoke-HarnessTool 'editor_status' | ConvertFrom-Json
	if ( $status.IsPlaying ) { throw 'End manual play before running automated tests in the shared editor.' }
	if ( $status.SceneHasUnsavedChanges ) { throw 'Save the current scene before testing.' }
	if ( $status.IsCompiling -or -not $status.LastCompileSucceeded ) { throw 'Wait for the editor to finish compiling successfully.' }
	if ( -not $status.IsPlaying ) {
		# Broken scripts in a selected addon fail the run; others are only reported, so one chat's
		# unfinished file does not stop another's tests.
		foreach ( $problem in Update-HarnessScripts ) {
			$mine = $selected | Where-Object { $problem -match "(^|[ /])$_/" }
			if ( $mine ) { Write-Host "FAIL compile: $problem"; $failed++ } else { Write-Host "BROKEN elsewhere: $problem" }
		}
		Open-HarnessTestScene
		Invoke-HarnessTool 'play_start' | Out-Null
		$startedPlay = $true
		$cursor = Get-HarnessConsoleCursor
		Wait-HarnessPlay
	}

	$report = Invoke-HarnessScript ( Join-Path $PSScriptRoot 'RunTests.cs' ) @{ ROOT = $BuildkitRoot; ADDONS = ( $selected -join ',' ); FILTER = $Filter; SCALE = $( if ( $Crowd64 ) { "64" } elseif ( $Scale ) { '1' } else { '0' } ) }
	$edited = @( Get-HarnessChangedScripts )
	if ( $report.error -and -not $edited.Count ) { throw $report.error }

	if ( -not $edited.Count ) {
	# A test that throws the player about is put right for the next one, but never silently.
	foreach ( $line in $report.'player moved' ) { Write-Host "PLAYER MOVED $line" -ForegroundColor Yellow }
	foreach ( $addon in $selected ) {
		$results = $report.$addon
		if ( -not $results -or @( $results.PSObject.Properties ).Count -eq 0 ) {
			Write-Host "FAIL ${addon}: no tests found"
			$failed++
			continue
		}
		foreach ( $result in $results.PSObject.Properties ) {
			if ( $result.Value -eq 'pass' ) { Write-Host "PASS ${addon}: $($result.Name)"; $passed++ }
			else { Write-Host "FAIL ${addon}: $($result.Name): $( $result.Value -join ' | ' )"; $failed++ }
		}
	}

	# Warnings and errors logged during the run count as failures: fix them as they appear.
	# A test that drives a failure path on purpose may expect its log line: tools/ExpectedConsole/<addon>.txt
	# holds one regular expression per line (# starts a comment saying which test logs it and why).
	$expected = @( foreach ( $addon in $selected ) {
		$file = Join-Path $BuildkitRoot "tools/ExpectedConsole/$addon.txt"
		if ( Test-Path $file ) { Get-Content $file | Where-Object { $_ -and $_ -notmatch '^\s*#' } }
	} )
	# "SomeTests => expression" counts only when that test ran, and only for a line logged once.
	$tied = @( foreach ( $line in $expected | Where-Object { $_ -match '^\w+ => ' } ) {
		$test, $pattern = $line -split ' => ', 2
		if ( $selected | Where-Object { $report.$_.PSObject.Properties.Name -contains $test } ) { $pattern }
	} )
	$expected = @( $expected | Where-Object { $_ -notmatch '^\w+ => ' } )
	foreach ( $problem in Get-HarnessConsoleProblems $cursor ) {
		if ( $tied | Where-Object { $problem -match $_ } ) { Write-Host "EXPECTED console: $problem"; continue }
		if ( $expected | Where-Object { ( $problem -replace ' \(x\d+\)$', '' ) -match $_ } ) { Write-Host "EXPECTED console: $problem"; continue }
		Write-Host "FAIL console: $problem"; $failed++
	}
	}
}
finally {
	# Play may already have ended. Stopping it again would replace the run's own error with "Not playing".
	try { if ( $startedPlay -and ( Invoke-HarnessTool 'editor_status' | ConvertFrom-Json ).IsPlaying ) { Invoke-HarnessTool 'play_stop' | Out-Null } }
	finally { Exit-Harness }
}

if ( $edited.Count ) {
	Write-Host "NO RESULT: scripts changed during the run: $( $edited -join ', ' )"
	if ( $Again ) { Write-Host 'FAIL: they changed again in the second run. Run it once nobody is saving scripts.'; exit 1 }
	Write-Host 'Starting over once with the new code.'
	& $PSCommandPath @PSBoundParameters -Again
	exit $LASTEXITCODE
}

Write-Host "$passed passed, $failed failed"
if ( $failed -gt 0 ) { exit 1 }
exit 0
