<#
.SYNOPSIS
Runs the Buildkit play-mode tests in Buildkit Play.

.DESCRIPTION
Each addon keeps its tests in <addon>/Tests/<Prefix>*Tests.csx (never published). A test file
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

	# Run only test classes whose name contains this.
	[string] $Filter = '',

	# Also run the integration scale benchmarks (BuildkitScale*). They build thousands of objects
	# and are heavy on the PC, so normal runs leave them out.
	[switch] $Scale,

	# Run the strict crowd alone, once, with 64 simulated owners.
	[switch] $Crowd64
)

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Harness.ps1' )

$all = @( 'circuit', 'blueprint', 'stack', 'align', 'access', 'safeguard', 'integration' )
$selected = @( $all | Where-Object { -not $Only -or ( $Only -split ',' ) -contains $_ } )
if ( $Crowd64 ) {
	if ( $Only -or $Filter -or $Scale ) { throw "Use -Crowd64 alone for strict acceptance." }
	$selected = @( "integration" )
	$Filter = "BuildkitScaleCrowdTests"
}
$failed = 0
$passed = 0
$startedPlay = $false

Enter-Harness "test:$( $selected -join ',' )"
try {
	Confirm-HarnessEditor
	$status = Invoke-HarnessTool 'editor_status' | ConvertFrom-Json
	if ( $status.IsPlaying ) { throw 'End manual play before running automated tests in the shared editor.' }
	if ( $status.SceneHasUnsavedChanges ) { throw 'Save the current scene before testing.' }
	if ( $status.IsCompiling -or -not $status.LastCompileSucceeded ) { throw 'Wait for the editor to finish compiling successfully.' }
	if ( -not $status.IsPlaying ) {
		Invoke-HarnessTool 'play_start' | Out-Null
		$startedPlay = $true
		$cursor = Get-HarnessConsoleCursor
		# Give the scene time to spawn the local player and Sandbox's systems.
		Start-Sleep -Seconds 15
	}

	$report = Invoke-HarnessScript ( Join-Path $PSScriptRoot 'RunTests.cs' ) @{ ROOT = $BuildkitRoot; ADDONS = ( $selected -join ',' ); FILTER = $Filter; SCALE = $( if ( $Crowd64 ) { "64" } elseif ( $Scale ) { '1' } else { '0' } ) }
	if ( $report.error ) { throw $report.error }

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
	foreach ( $problem in Get-HarnessConsoleProblems $cursor ) {
		if ( $expected | Where-Object { ( $problem -replace ' \(x\d+\)$', '' ) -match $_ } ) { Write-Host "EXPECTED console: $problem"; continue }
		Write-Host "FAIL console: $problem"; $failed++
	}
}
finally {
	try { if ( $startedPlay ) { Invoke-HarnessTool 'play_stop' | Out-Null } }
	finally { Exit-Harness }
}

Write-Host "$passed passed, $failed failed"
if ( $failed -gt 0 ) { exit 1 }
