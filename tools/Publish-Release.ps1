# The nine release addons, one after another, after the release Extender has its number (Docs/Workshop/Release-Run.md).
# Without -Go it only shows. With -Go each item goes through workshop/Workshop.ps1 update, with all of its checks and
# typed confirmations, and is then read back from Steam. It stops at the first failure; -From <name> continues there.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/Publish-Release.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/Publish-Release.ps1 -Go [-From align] [-RemoveOthers circuit,access]
param(
	[switch] $Go,
	[string] $From,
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

function Get-Note( [string] $name ) {
	$page = Join-Path $root "Docs\Workshop\$( $WorkshopItems[$name] ).md"
	$note = [regex]::Match( ( [IO.File]::ReadAllText( $page ) -replace "`r`n", "`n" ), '(?ms)^## Change notes \(release\)\s*\n+```text\n(.*?)\n```' ).Groups[1].Value
	if ( -not $note ) { throw "$page has no release change note." }
	if ( $note -cmatch '(?<![A-Z_])(DEV_)?EXTENDER_LINK(?![A-Z_])' ) { throw "The change note in $page still holds EXTENDER_LINK: run tools/Set-ReleaseIds.ps1." }
	$note
}

# One line of what Steam says, and what is not as it has to be.
function Read-Back( [string] $name ) {
	# The rules and numbers are read anew: Set-ReleaseIds.ps1 changes them during the run.
	. ( Join-Path $root 'tools\ReleaseRules.ps1' )
	$id = Get-ItemId $name 'Release'
	if ( -not $id ) { return @{ Line = 'no item yet'; Wrong = @( 'no item' ) } }
	$local = Get-LocalPage $name 'Release'
	Open-Steam
	try { $live = Read-Live $id }
	finally { [SteamPage]::Close() }
	$visibility = $visibilities[$live.Visibility]
	$extender = [long] $ReleaseExtender.Release.Item
	$copy = Get-Copy $name 'Release'
	$files = if ( Test-Path -LiteralPath $copy.Folder ) { @( Get-ChildItem -LiteralPath $copy.Folder -Recurse -File ).Count } else { '-' }
	$wrong = @()
	if ( $visibility -ne 'public' ) { $wrong += "visibility is $visibility" }
	if ( ( Get-Game $live ) -ne "$ReleaseOrg.$( $ReleaseExtender.Release.Ident )" ) { $wrong += "parent is $( Get-Game $live )" }
	if ( -not $extender -or $live.Required -notcontains [uint64] $extender ) { $wrong += 'the Extender is not a required item' }
	if ( $null -ne $local.Description -and ( Get-Flat $local.Description ) -cne ( Get-Flat $live.Description ) ) { $wrong += 'the description is not the one here' }
	@{ Line = "item $id, $visibility, parent $( Get-Game $live ), required $( $live.Required -join ',' ), updated $( Get-Updated $live ), copy $files files"; Wrong = $wrong }
}

if ( -not $ReleaseExtender.Release.Item ) {
	if ( $Go ) { throw 'The release Extender has no number yet: upload it, then run tools/Set-ReleaseIds.ps1.' }
	'BLOCKED for -Go: the release Extender has no number yet.'
}

# Records whatever an earlier, stopped run uploaded and fills the link in; does nothing when there is nothing to do.
if ( $Go ) {
	& powershell -NoProfile -ExecutionPolicy Bypass -File ( Join-Path $root 'tools\Set-ReleaseIds.ps1' )
	if ( $LASTEXITCODE ) { throw 'tools/Set-ReleaseIds.ps1 failed.' }
}

foreach ( $name in $order ) {
	$id = Get-ItemId $name 'Release'
	$clean = $RemoveOthers -contains 'all' -or $RemoveOthers -contains $name
	"== $name Release | $( if ( $id ) { "item $id" } else { 'NEW public item' } )$( if ( $clean ) { ' | removes other live pictures' } )"
	$note = try { Get-Note $name } catch { if ( $Go ) { throw }; "PROBLEM: $( $_.Exception.Message )" }
	$arguments = @{ Name = $name; Channel = 'Release'; Apply = $true; Note = $note; RemoveOthers = $clean }
	if ( -not $id ) { $arguments.New = $true; $arguments.Visibility = 'public' }
	if ( -not $Go ) {
		"  note: $( if ( $note -like 'PROBLEM:*' ) { $note } else { "$( $note.Length ) characters" } )"
		if ( $id ) { "  now: $( ( Read-Back $name ).Line )" }
		continue
	}

	$record = Join-Path $root "Exports\Workshop\uploaded-$name-Release.txt"
	$started = [DateTime]::UtcNow
	try {
		& ( Join-Path $root 'workshop\Workshop.ps1' ) update @arguments
		# The record is written only after the publisher succeeded.
		if ( -not ( Test-Path -LiteralPath $record ) -or ( Get-Item -LiteralPath $record ).LastWriteTimeUtc -lt $started ) { throw 'the content was not uploaded.' }
		if ( -not $id ) {
			& powershell -NoProfile -ExecutionPolicy Bypass -File ( Join-Path $root 'tools\Set-ReleaseIds.ps1' )
			if ( $LASTEXITCODE ) { throw 'the new number was not recorded (tools/Set-ReleaseIds.ps1).' }
		}
		$back = Read-Back $name
		"  Steam: $( $back.Line )"
		if ( $back.Wrong.Count ) { throw ( $back.Wrong -join '; ' ) }
	}
	catch {
		"== STOPPED at $name`: $( $_.Exception.Message )"
		"   Continue with: powershell -NoProfile -ExecutionPolicy Bypass -File tools/Publish-Release.ps1 -Go -From $name"
		exit 1
	}
}
if ( $Go ) { '== all done.' } else { 'Nothing was uploaded or written.' }
