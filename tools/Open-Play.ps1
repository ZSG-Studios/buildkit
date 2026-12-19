<#
.SYNOPSIS
Opens Buildkit Play: Sandbox with all four addons loaded, for trying the tools by hand.

.DESCRIPTION
play/ is an addon project whose Assets link (directory junctions) to each addon's real folders,
so edits show up at once. The junctions are made here on first use; git ignores them. Press
Play in the editor, then open the spawn menu's Tools tab: Circuit, Blueprint, Stack and Align
tools are listed there.

Don't run Play and the harness on the same addon edits at the same moment: they are separate
editors and each loads the scripts on its own.
#>
param( [switch] $NoLaunch )

$root = Split-Path -Parent $PSScriptRoot
$assets = Join-Path $root 'play/Assets'

$links = [ordered]@{
	'circuit'        = 'circuit/Assets/circuit'
	'entity/circuit' = 'circuit/Assets/entity/circuit'
	'blueprint'      = 'blueprint/Assets/blueprint'
	'stack'          = 'stack/Assets/stack'
	'align'          = 'align/Assets/align'
}
foreach ( $name in $links.Keys ) {
	$link = Join-Path $assets $name
	$target = Join-Path $root $links[$name]
	if ( Test-Path $link ) { continue }
	New-Item -ItemType Directory -Force ( Split-Path -Parent $link ) | Out-Null
	New-Item -ItemType Junction -Path $link -Target $target | Out-Null
	Write-Host "linked play/Assets/$name -> $($links[$name])"
}

if ( $NoLaunch ) { return }

. ( Join-Path $PSScriptRoot 'Harness.ps1' )
$engine = Split-Path -Parent ( Split-Path -Parent ( Split-Path -Parent ( Get-SboxCli ) ) )
Start-Process -FilePath ( Join-Path $engine 'sbox-dev.exe' ) -ArgumentList @( '-project', "`"$( Join-Path $root 'play/play.sbproj' )`"", '-mcp' )
Write-Host 'Opening Buildkit Play in the s&box editor. Press Play, then the Tools tab of the spawn menu.'
