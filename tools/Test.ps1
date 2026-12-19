<#
.SYNOPSIS
Runs the Buildkit play-mode tests in the harness editor.

.DESCRIPTION
Each addon keeps its tests in <addon>/Tests/<Prefix>*Tests.csx (never published). A test file
declares `public static class <Name>Tests` with `public static string Run()`, which returns ""
when all its checks pass, or the failures. Use <Prefix>Check (generated from
shared/tests/Check.csx.tmpl) to collect checks.

This script takes the harness lock, puts the harness editor in play mode, loads each selected
addon's scripts and tests into it, runs every test class and prints PASS/FAIL per test.
Exit code 0 only when every test passed.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test.ps1 -Only stack -Filter Spawn
#>
param(
	# Addon folders to test, comma separated. Default: all.
	[string] $Only,

	# Run only test classes whose name contains this.
	[string] $Filter = ''
)

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Harness.ps1' )

$all = @( 'circuit', 'blueprint', 'stack', 'align' )
$selected = @( $all | Where-Object { -not $Only -or ( $Only -split ',' ) -contains $_ } )
$failed = 0
$passed = 0

Enter-Harness "test:$( $selected -join ',' )"
try {
	Confirm-HarnessEditor
	$status = Invoke-HarnessTool 'editor_status' | ConvertFrom-Json
	if ( -not $status.IsPlaying ) {
		Invoke-HarnessTool 'play_start' | Out-Null
		# Give the scene time to spawn the local player and Sandbox's systems.
		Start-Sleep -Seconds 15
	}

	$report = Invoke-HarnessScript ( Join-Path $PSScriptRoot 'RunTests.cs' ) @{ ROOT = $BuildkitRoot; ADDONS = ( $selected -join ',' ); FILTER = $Filter }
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
}
finally {
	Exit-Harness
}

Write-Host "$passed passed, $failed failed"
if ( $failed -gt 0 ) { exit 1 }
