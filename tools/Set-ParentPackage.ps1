<#
.SYNOPSIS
Sets ParentPackage, and nothing else, in the nine addons' .sbproj files, and shows each change.

.DESCRIPTION
-Root is a folder of addon copies (<addon>/<addon>.sbproj), such as New-AddonRelease.ps1 builds. Changing the
working projects in this checkout needs -WorkingFiles as well. Only the official Sandbox, facepunch.sandbox, is
accepted as a parent.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Set-ParentPackage.ps1 -Root Exports/AddonPublishDev -Parent facepunch.sandbox
#>
param(
	[Parameter( Mandatory )][ValidatePattern( '^[a-z0-9_]+\.[a-z0-9_]+$' )][string] $Parent,
	[string] $Root,
	[switch] $WorkingFiles
)

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'ReleaseRules.ps1' )
if ( $Parent -cne $ReleaseParent ) { throw "'$Parent' is not $ReleaseParent; nothing was changed." }
$repository = Split-Path -Parent $PSScriptRoot
if ( -not $Root ) { $Root = $repository }
$Root = ( Resolve-Path -LiteralPath $Root ).Path.TrimEnd( '\' )
$working = $Root -eq $repository -or $Root -eq ( Split-Path -Parent $repository )
if ( $working -and -not $WorkingFiles ) { throw 'These are the working projects. Pass -Root with a folder of copies, or -WorkingFiles to change them.' }

$paths = foreach ( $name in $ReleaseItems.Keys ) {
	$path = Join-Path ( Get-ProjectFolder $Root $name ) "$name.sbproj"
	# The turret has its own repository, which need not be on this PC.
	if ( $name -eq 'circuit_turret' -and -not ( Test-Path -LiteralPath ( Split-Path -Parent $path ) ) ) { continue }
	if ( -not ( Test-Path -LiteralPath $path ) ) { throw "Missing $path; nothing was changed." }
	if ( [regex]::Matches( [IO.File]::ReadAllText( $path ), '"ParentPackage"\s*:' ).Count -ne 1 ) { throw "$path does not name one ParentPackage; nothing was changed." }
	$path
}
foreach ( $path in $paths ) {
	$before = [IO.File]::ReadAllLines( $path )
	Set-ProjectValue $path 'ParentPackage' $Parent
	$after = [IO.File]::ReadAllLines( $path )
	"== $path"
	$same = $true
	for ( $i = 0; $i -lt $before.Count; $i++ ) {
		if ( $before[$i] -cne $after[$i] ) { "-$( $before[$i] )"; "+$( $after[$i] )"; $same = $false }
	}
	if ( $same ) { "unchanged: already $Parent" }
}
