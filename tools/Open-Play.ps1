# Validate the main checkout and open or reuse Buildkit Play.
param( [switch] $NoLaunch )

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Harness.ps1' )
Confirm-MainProject
$root = Split-Path -Parent $PSScriptRoot
$assets = Join-Path $root 'play/Assets'

$links = [ordered]@{
	'circuit'        = 'circuit/Assets/circuit'
	'entity/circuit' = 'circuit/Assets/entity/circuit'
	'blueprint'      = 'blueprint/Assets/blueprint'
	'stack'          = 'stack/Assets/stack'
	'align'          = 'align/Assets/align'
	'access'         = 'access/Assets/access'
	'safeguard'     = 'safeguard/Assets/safeguard'
}
# These links are local to Play. No tests enter an addon package.
foreach ( $suite in 'circuit','blueprint','align','stack','access','safeguard','integration' ) {
	$links["buildkit_tests/$suite"] = "$suite/Tests"
}
foreach ( $name in $links.Keys ) {
	$link = Join-Path $assets $name
	$target = Join-Path $root $links[$name]
	if ( -not ( Test-Path -LiteralPath $target -PathType Container ) ) { throw "Missing addon directory $target" }
	if ( Test-Path -LiteralPath $link ) {
		$item = Get-Item -LiteralPath $link -Force
		if ( $item.LinkType -ne 'Junction' -or [IO.Path]::GetFullPath([string]@($item.Target)[0]) -ne [IO.Path]::GetFullPath($target) ) {
			throw "Incorrect Play link $link. Expected a junction to $target."
		}
		continue
	}
	New-Item -ItemType Directory -Force ( Split-Path -Parent $link ) | Out-Null
	New-Item -ItemType Junction -Path $link -Target $target | Out-Null
	Write-Host "linked play/Assets/$name -> $($links[$name])"
}

if ( $NoLaunch ) { return }
Enter-Harness 'open-play'
try {
	if ( Get-HarnessProcess ) { Write-Host 'Reusing Buildkit Play.'; return }
	Start-HarnessEditor -Interactive
	Wait-HarnessEditor
	Write-Host 'Buildkit Play is ready.'
}
finally { Exit-Harness }
