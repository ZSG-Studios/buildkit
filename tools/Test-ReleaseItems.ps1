# Before an upload: builds the addon copies of one channel and says per item whether anything stands in the way.
# Local only: nothing is uploaded or written to Steam. GREEN or RED per item; exit code 1 when anything is red.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test-ReleaseItems.ps1 -Channel Dev -Commit <hash>
param(
	[Parameter( Mandatory )][ValidateSet( 'Release', 'Dev' )][string] $Channel,
	# The commit the uploads are meant to come from.
	[string] $Commit = 'HEAD',
	[string[]] $Name
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
. ( Join-Path $root 'workshop\Items.ps1' )
. ( Join-Path $root 'workshop\Page.ps1' )
. ( Join-Path $root 'workshop\Update.ps1' )
Set-Location $root
$full = git rev-parse --short --verify "$Commit^{commit}"
if ( $LASTEXITCODE ) { throw "$Commit is not a commit." }
$addons = @( $ReleaseItems.Keys )
if ( -not $Name ) { $Name = $addons }

"Building the $Channel copies; they are to hold commit $full."
Build-Copies $addons $Channel $true

$side = if ( $Channel -eq 'Dev' ) { 'DEV' } else { 'release' }
$red = 0
foreach ( $one in $Name ) {
	$copy = Get-Copy $one $Channel
	$id = Get-ItemId $one $Channel
	$local = Get-LocalPage $one $Channel
	$problems = New-Object System.Collections.Generic.List[string]
	foreach ( $problem in @( Get-CopyProblems $one $Channel $copy ) + @( Get-Problems $local ) ) { $problems.Add( $problem ) }

	$folder = $copy.Sources[0]
	if ( $one -eq 'circuit_turret' -and -not $folder.StartsWith( "$root\", 'OrdinalIgnoreCase' ) ) { $from = 'outside git' }
	else {
		$from = $full
		$dirty = @( git status --porcelain -- $folder )
		if ( $dirty.Count ) { $problems.Add( "uncommitted: $( ( $dirty | ForEach-Object { $_.Substring( 3 ) } ) -join ', ' )" ) }
		git diff --quiet $full HEAD -- $folder
		if ( $LASTEXITCODE ) { $problems.Add( "changed since $full" ) }
	}
	if ( $null -eq $local.Description ) { $problems.Add( 'no page text' ) }
	# An existing item keeps the thumbnail it has; a new one needs a file.
	if ( -not $local.Thumbnail -and -not $id ) { $problems.Add( 'no thumbnail' ) }

	$page = Join-Path $root "Docs\Workshop\$( $WorkshopItems[$one] ).md"
	$note = [regex]::Match( ( [IO.File]::ReadAllText( $page ) -replace "`r`n", "`n" ), "(?ms)^## Change notes \($side\)\s*\n+``````text\n(.*?)\n``````" ).Groups[1].Value
	if ( -not $note ) { $problems.Add( "no change note ($side)" ) }
	elseif ( $note -cmatch '(?<![A-Z_])(DEV_)?EXTENDER_LINK(?![A-Z_])' ) { $problems.Add( 'the change note still holds EXTENDER_LINK' ) }

	$parent = if ( Test-Path -LiteralPath $copy.Project ) { ( Get-Content -Raw -LiteralPath $copy.Project | ConvertFrom-Json ).Metadata.ParentPackage }
	$verdict = if ( $problems.Count ) { 'RED  '; $red++ } else { 'GREEN' }
	"$verdict $one $Channel | $( if ( $id ) { "item $id" } else { 'NEW item (-New -Visibility public)' } ) | parent $parent | from $from | text $( [Text.Encoding]::UTF8.GetByteCount( "$( $local.Description )" ) ) B, $( $local.Gallery.Count ) gallery, note $( $note.Length ) chars"
	foreach ( $problem in $problems ) { "        $problem" }
}
if ( $red ) { "== $red red."; exit 1 }
'== all green.'
