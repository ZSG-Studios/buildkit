<#
.SYNOPSIS
Builds the copies of the nine addon projects that would be uploaded to one channel. It never publishes.

.DESCRIPTION
Each copy holds the project file, Assets (without Assets/Code), Localization and ProjectSettings. Both channels load in facepunch.sandbox;
only the copy gets the channel's title and the channel's own Workshop item. A number that belongs to the other channel or
to another addon is refused, also when an earlier copy holds it: the publisher writes a new item's number into
the copy, so record it in ReleaseRules.ps1 before building again.

A copy that still holds a file or a word of a removed feature is refused (Find-Removed in ReleaseRules.ps1).

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/New-AddonRelease.ps1 -Channel Dev
#>
param(
	[Parameter( Mandatory )][ValidateSet( 'Release', 'Dev' )][string] $Channel,
	[string] $Out,
	[string] $Source
)

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'ReleaseRules.ps1' )
$repository = Split-Path -Parent $PSScriptRoot
if ( -not $Source ) { $Source = $repository }
$Source = ( Resolve-Path -LiteralPath $Source ).Path.TrimEnd( '\' )
if ( -not $Out ) { $Out = Join-Path $repository "Exports\AddonPublish$( if ( $Channel -eq 'Dev' ) { 'Dev' } )" }
$Out = [IO.Path]::GetFullPath( $Out )
if ( $Out -eq $Source -or $Out -eq ( Split-Path -Parent $Source ) ) { throw "Refusing to build into $Out" }

# Everything is checked before anything is removed or written.
$plan = foreach ( $name in $ReleaseItems.Keys ) {
	$folder = Get-ProjectFolder $Source $name
	$project = Join-Path $folder "$name.sbproj"
	# The turret has its own repository, which need not be on this PC. Its old copy goes, so nobody uploads it.
	if ( $name -eq 'circuit_turret' -and -not ( Test-Path -LiteralPath $folder ) ) {
		Write-Host "note: $folder is not there, no copy of the turret"
		Remove-Item -LiteralPath ( Join-Path $Out $name ) -Recurse -Force -ErrorAction SilentlyContinue
		continue
	}
	if ( -not ( Test-Path -LiteralPath $project ) ) { throw "Missing $project" }
	$named = ( Get-Content -Raw -LiteralPath $project | ConvertFrom-Json ).Metadata.ParentPackage
	if ( $named -cne $ReleaseParent ) { throw "$name refused: its project loads in '$named', not $ReleaseParent." }
	$recorded = $ReleaseItems[$name][$Channel]
	$earlier = Join-Path $Out "$name\$name.sbproj"
	if ( Test-Path -LiteralPath $earlier ) {
		$held = Get-ProjectItem $earlier
		if ( $held -and -not $recorded ) { throw "$name $Channel refused: the earlier copy holds item $held, which ReleaseRules.ps1 does not know. Record it first." }
		Assert-ReleaseItem $held $name $Channel $( if ( $held ) { $recorded } else { 0 } )
	}
	# A working project left on the other channel's item after an upload is put right by the table; a number
	# the table does not know is not.
	$own = Get-ProjectItem $project
	if ( $own -and $own -ne $ReleaseItems[$name].Release -and $own -ne $ReleaseItems[$name].Dev ) { throw "$name refused: its project names item $own, which ReleaseRules.ps1 does not know." }
	Assert-ReleaseItem $recorded $name $Channel $recorded
	[pscustomobject]@{ Name = $name; Folder = $folder; Item = $recorded }
}
if ( ( Test-Path -LiteralPath $Out ) -and ( Get-ChildItem -LiteralPath $Out -Recurse -Force -Attributes ReparsePoint ) ) { throw "$Out holds links. Remove them by hand first." }

foreach ( $entry in $plan ) {
	$name = $entry.Name
	$target = Join-Path $Out $name
	if ( Test-Path -LiteralPath $target ) { Remove-Item -LiteralPath $target -Recurse -Force }
	New-Item -ItemType Directory -Force $target | Out-Null
	$project = Join-Path $target "$name.sbproj"
	Copy-Item -LiteralPath ( Join-Path $entry.Folder "$name.sbproj" ) -Destination $project
	foreach ( $folder in 'Assets', 'Localization', 'ProjectSettings' ) {
		$from = Join-Path $entry.Folder $folder
		if ( -not ( Test-Path -LiteralPath $from ) ) { continue }
		if ( Get-ChildItem -LiteralPath $from -Recurse -Force -Attributes ReparsePoint ) { throw "$from holds links; a copy would follow them." }
		Copy-Item -LiteralPath $from -Destination $target -Recurse
	}
	# C# under Assets/Code is for compiled games and the dropped Extender; no Sandbox addon carries it.
	$code = Join-Path $target 'Assets\Code'
	if ( Test-Path -LiteralPath $code ) { Remove-Item -LiteralPath $code -Recurse -Force }
	# The engine's placeholder textures: the editor writes its own under materials/default, and every player has them.
	Get-ChildItem -Path ( Join-Path $target 'Assets\materials\default\*.generated.vtex_c' ) -ErrorAction SilentlyContinue | Remove-Item
	$title = ( Get-Content -Raw -LiteralPath $project | ConvertFrom-Json ).Title -replace '^\[DEV\] ', ''
	Set-ProjectValue $project 'Title' $( if ( $Channel -eq 'Dev' ) { "[DEV] $title" } else { $title } )
	if ( $entry.Item ) { Set-ProjectValue $project 'WorkshopId' ([long] $entry.Item) }
	elseif ( Get-ProjectItem $project ) { throw "$name $Channel has no item yet, but its project names one." }
}

& ( Join-Path $PSScriptRoot 'Set-ParentPackage.ps1' ) -Root $Out -Parent $ReleaseParent | Out-Null
foreach ( $entry in $plan ) {
	$project = Join-Path $Out "$( $entry.Name )\$( $entry.Name ).sbproj"
	$json = Get-Content -Raw -LiteralPath $project | ConvertFrom-Json
	$files = @( Get-ChildItem -LiteralPath ( Split-Path -Parent $project ) -Recurse -File ).Count
	"$( $entry.Name ): '$( $json.Title )' item $( Get-ProjectItem $project ) loads in $( $json.Metadata.ParentPackage ), $files files"
}
# Fixes.md 96: nothing of a removed feature goes up. The list and its few allowed places are in ReleaseRules.ps1.
$left = foreach ( $entry in $plan ) {
	foreach ( $hit in Find-Removed ( Join-Path $Out $entry.Name ) ) { "  $( $entry.Name ): $( $hit.File )$( if ( $hit.Line ) { ":$( $hit.Line )" } ) has '$( $hit.Word )'" }
}
if ( $left ) { throw "Refused: the copies in $Out still hold removed features:`n$( $left -join "`n" )" }
"== built in $Out. Nothing was published."
