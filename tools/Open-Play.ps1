# Validate the main checkout and open or reuse a Buildkit Play test editor (1 by default, or the second one).
# -NoTurret leaves the Kestrel turret, a project of its own, out of Play. Close the editor first.
param( [switch] $NoLaunch, [ValidateSet( 1, 2 )] [int] $Editor = 1, [switch] $NoTurret )

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Harness.ps1' )
. ( Join-Path $PSScriptRoot 'SharedAssets.ps1' )
& ( Join-Path $PSScriptRoot 'Check-Lock.ps1' )
Confirm-MainProject
$root = Split-Path -Parent $PSScriptRoot
Use-HarnessSlot $Editor
$assets = Join-Path $script:HarnessFolder 'Assets'

# The second editor's project is generated from the first: its own cache, settings and ident (so the two do
# not share saved data), and junctions to the same scripts and scenes.
if ( $Editor -ne 1 ) {
	$first = Join-Path $root 'play'
	New-Item -ItemType Directory -Force $assets | Out-Null
	$project = [IO.File]::ReadAllText( ( Join-Path $first 'play.sbproj' ) )
	$project = $project.Replace( '"Buildkit Play"', "`"Buildkit Play $Editor`"" ).Replace( '"buildkit_play"', "`"buildkit_play$Editor`"" )
	$target = Join-Path $script:HarnessFolder 'play.sbproj'
	if ( -not ( Test-Path $target ) -or [IO.File]::ReadAllText( $target ) -cne $project ) {
		[IO.File]::WriteAllText( $target, $project, [Text.UTF8Encoding]::new( $false ) )
	}
	foreach ( $name in 'Localization', 'ProjectSettings' ) {
		$copy = Join-Path $script:HarnessFolder $name
		if ( -not ( Test-Path $copy ) ) { Copy-Item -Recurse ( Join-Path $first $name ) $copy }
	}
}

$links = [ordered]@{
	'circuit'        = 'circuit/Assets/circuit'
	'entity/circuit' = 'circuit/Assets/entity/circuit'
	'blueprint'      = 'blueprint/Assets/blueprint'
	'stack'          = 'stack/Assets/stack'
	'align'          = 'align/Assets/align'
	'access'         = 'access/Assets/access'
	'safeguard'     = 'safeguard/Assets/safeguard'
	'sign'       = 'sign/Assets/sign'
	'surface'        = 'surface/Assets/surface'
}
# These links are local to Play. No tests enter an addon package.
foreach ( $suite in 'circuit','blueprint','align','stack','access','safeguard','sign','surface','integration' ) {
	$links["buildkit_tests/$suite"] = "$suite/Tests"
}
if ( $Editor -ne 1 ) {
	foreach ( $name in 'Server', 'Shared', 'scenes', 'materials' ) { $links[$name] = "play/Assets/$name" }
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
	Write-Host "linked $link -> $( $links[$name] )"
}

# Optional content from the sibling turret checkout: linked only when it is there.
$optional = [ordered]@{
	'turret'          = '../circuit_turret/Assets/turret'
}
# The checks call this with -NoLaunch: they leave the choice made when Play was opened as it is.
foreach ( $name in $optional.Keys ) {
	if ( $NoLaunch -and -not $NoTurret ) { continue }
	$link = Join-Path $assets $name
	$target = [IO.Path]::GetFullPath( ( Join-Path $root $optional[$name] ) )
	if ( $NoTurret ) {
		if ( Test-Path -LiteralPath $link ) {
			if ( ( Get-Item -LiteralPath $link -Force ).LinkType -ne 'Junction' ) { throw "$link is not a link; not removed." }
			# Only the link goes, never the files behind it.
			[IO.Directory]::Delete( $link, $false )
			Write-Host "left out $link"
		}
		continue
	}
	if ( ( Test-Path -LiteralPath $link ) -or -not ( Test-Path -LiteralPath $target -PathType Container ) ) { continue }
	New-Item -ItemType Junction -Path $link -Target $target | Out-Null
	Write-Host "linked $link -> $( $optional[$name] )"
}

if ( $NoLaunch ) { return }
Enter-Harness 'open-play' -Editor $Editor
try {
	Assert-OnlySharedEditor ( Join-Path $script:HarnessFolder 'play.sbproj' )
	if ( Get-HarnessProcess ) { Assert-HarnessNoWorkshopAddons; Write-Host 'Reusing Buildkit Play.'; return }
	Start-HarnessEditor
	Wait-HarnessEditor
	Assert-HarnessNoWorkshopAddons
	Write-Host 'Buildkit Play is ready.'
}
finally { Exit-Harness }
