# The nine addons of one channel, one after another (Docs/Workshop/Publishing.md).
# Without -Go it only shows. With -Go each item goes through workshop/Workshop.ps1 update, with all of its checks and
# typed confirmations (content, then page: two per item), and is then read back from Steam. It stops at the first failure;
# -From <name> continues there.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/Publish-Release.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/Publish-Release.ps1 -Go [-Channel Dev] [-From align] [-Only circuit,align] [-RemoveOthers circuit,access]
param(
	[ValidateSet( 'Release', 'Dev' )][string] $Channel = 'Release',
	[switch] $Go,
	[string] $From,
	# Only these items, in the usual order.
	[string[]] $Only = @(),
	# Items whose new pictures are in: their other live gallery pictures are removed. 'all' for every one.
	[string[]] $RemoveOthers = @()
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
. ( Join-Path $root 'workshop\Items.ps1' )
. ( Join-Path $root 'workshop\Page.ps1' )
. ( Join-Path $root 'workshop\Update.ps1' )
Set-Location $root

$order = 'circuit', 'access', 'align', 'blueprint', 'safeguard', 'stack', 'circuit_turret', 'sign', 'surface'
$RemoveOthers = @( $RemoveOthers -split ',' | Where-Object { $_ } )
foreach ( $one in $RemoveOthers ) { if ( $one -ne 'all' -and $order -notcontains $one ) { throw "-RemoveOthers: unknown item '$one'." } }
if ( $From ) {
	$at = [array]::IndexOf( $order, $From )
	if ( $at -lt 0 ) { throw "-From: one of $( $order -join ', ' )." }
	$order = $order[$at..( $order.Count - 1 )]
}

$Only = @( $Only -split ',' | Where-Object { $_ } )
if ( $Only.Count ) {
	foreach ( $one in $Only ) { if ( $order -notcontains $one ) { throw "-Only: unknown item '$one', or before -From." } }
	$order = @( $order | Where-Object { $Only -contains $_ } )
}

function Get-Note( [string] $name ) {
	$page = Join-Path $root "Docs\Workshop\$( $WorkshopItems[$name] ).md"
	$side = if ( $Channel -eq 'Dev' ) { 'DEV' } else { 'release' }
	$note = [regex]::Match( ( [IO.File]::ReadAllText( $page ) -replace "`r`n", "`n" ), "(?ms)^## Change notes \($side\)\s*\n+``````text\n(.*?)\n``````" ).Groups[1].Value
	if ( -not $note ) { throw "$page has no $side change note." }

	$note
}

# One line of what Steam says, and what is not as it has to be.
function Read-Back( [string] $name ) {

	$id = Get-ItemId $name $Channel
	if ( -not $id ) { return @{ Line = 'no item yet'; Wrong = @( 'no item' ) } }
	$local = Get-LocalPage $name $Channel
	Open-Steam
	try { $live = Read-Live $id }
	finally { [SteamPage]::Close() }
	$visibility = $visibilities[$live.Visibility]

	$copy = Get-Copy $name $Channel
	$files = if ( Test-Path -LiteralPath $copy.Folder ) { @( Get-ChildItem -LiteralPath $copy.Folder -Recurse -File ).Count } else { '-' }
	$wrong = @()
	if ( $visibility -ne 'public' ) { $wrong += "visibility is $visibility" }
	if ( ( Get-Game $live ) -ne $ReleaseParent ) { $wrong += "parent is $( Get-Game $live )" }
	if ( $null -ne $local.Description -and ( Get-Flat $local.Description ) -cne ( Get-Flat $live.Description ) ) { $wrong += 'the description is not the one here' }
	@{ Line = "item $id, $visibility, parent $( Get-Game $live ), required $( $live.Required -join ',' ), updated $( Get-Updated $live ), copy $files files"; Wrong = $wrong }
}


foreach ( $name in $order ) {
	$id = Get-ItemId $name $Channel
	$clean = $RemoveOthers -contains 'all' -or $RemoveOthers -contains $name
	"== $name $Channel | $( if ( $id ) { "item $id" } else { 'NEW public item' } )$( if ( $clean ) { ' | removes other live pictures' } )"
	$note = try { Get-Note $name } catch { if ( $Go ) { throw }; "PROBLEM: $( $_.Exception.Message )" }
	$arguments = @{ Name = $name; Channel = $Channel; Apply = $true; Note = $note; RemoveOthers = $clean }
	if ( -not $id ) { $arguments.New = $true; $arguments.Visibility = 'public' }
	if ( -not $Go ) {
		"  note: $( if ( $note -like 'PROBLEM:*' ) { $note } else { "$( $note.Length ) characters" } )"
		if ( $id ) { "  now: $( ( Read-Back $name ).Line )" }
		continue
	}

	$record = Join-Path $root "Exports\Workshop\uploaded-$name-$Channel.txt"
	$started = [DateTime]::UtcNow
	try {
		& ( Join-Path $root 'workshop\Workshop.ps1' ) update @arguments
		# The record is written only after the publisher succeeded.
		if ( -not ( Test-Path -LiteralPath $record ) -or ( Get-Item -LiteralPath $record ).LastWriteTimeUtc -lt $started ) { throw 'the content was not uploaded.' }

		$back = Read-Back $name
		"  Steam: $( $back.Line )"
		if ( $back.Wrong.Count ) { throw ( $back.Wrong -join '; ' ) }
	}
	catch {
		"== STOPPED at $name`: $( $_.Exception.Message )"
		"   Continue with: powershell -NoProfile -ExecutionPolicy Bypass -File tools/Publish-Release.ps1 -Go -Channel $Channel -From $name"
		exit 1
	}
}
if ( $Go ) { '== all done.' } else { 'Nothing was uploaded or written.' }
