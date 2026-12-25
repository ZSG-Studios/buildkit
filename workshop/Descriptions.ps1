<#
.SYNOPSIS
Writes only the descriptions of every page of one channel, in one Steam session. Shows only, unless -Apply.

.DESCRIPTION
The eight addons (not the turret, nor the dropped Extender). Pages that already match are left alone. Every written page is
read back: the text has to be identical and hold the channel's collection link. Nothing else on a page changes.

.EXAMPLE
workshop/Descriptions.ps1 -Channel Dev
#>
param(
	[Parameter( Mandatory )][ValidateSet( 'Release', 'Dev' )][string] $Channel,
	[switch] $Apply
)
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Items.ps1' )
. ( Join-Path $PSScriptRoot 'Page.ps1' )

$collection = [uint64] ( Get-Content -Raw -LiteralPath ( Join-Path $PSScriptRoot 'collections.json' ) | ConvertFrom-Json ).$Channel
$link = "steamcommunity.com/sharedfiles/filedetails/?id=$collection"

Open-Steam
try {
	$me = [SteamPage]::SignedInUser()
	$change = @(); $problems = @()
	foreach ( $name in @( $WorkshopItems.Keys ) | Where-Object { $_ -notin 'circuit_turret', 'sandbox_extender' } ) {
		$id = Get-ItemId $name $Channel
		if ( -not $id ) { "== $name $Channel`: no item yet"; continue }
		$local = Get-LocalPage $name $Channel
		$text = if ( $null -ne $local.Description ) { Get-Flat $local.Description }
		$live = Read-Live $id
		$found = @( Get-Problems @{ Description = $local.Description; Gallery = @() } )
		if ( -not $text ) { $found += 'no text in the repository' }
		elseif ( -not $text.Contains( $link ) ) { $found += 'the text has no link to the collection' }
		if ( $live.Owner -ne $me ) { $found += 'the signed-in Steam account does not own this item' }

		"== $name $Channel (item $id)"
		foreach ( $problem in $found ) { "  PROBLEM: $problem"; $problems += "$name`: $problem" }
		if ( $text -and ( Get-Flat $live.Description ) -ceq $text ) { '  description: same'; continue }
		"  description: CHANGES ($( [Text.Encoding]::UTF8.GetByteCount( $live.Description ) ) -> $( [Text.Encoding]::UTF8.GetByteCount( "$text" ) ) bytes, from $( $local.From ))"
		$before = Get-Lines $live.Description; $after = Get-Lines $text
		foreach ( $line in $before ) { if ( $after -cnotcontains $line ) { "      - $line" } }
		foreach ( $line in $after ) { if ( $before -cnotcontains $line ) { "      + $line" } }
		$change += @{ Name = $name; Id = $id; Text = $text }
	}

	if ( -not $Apply ) { "$( $change.Count ) page(s) would change. Nothing was written." ; if ( $problems.Count ) { exit 1 }; return }
	if ( $problems.Count ) { throw "Nothing was written: $( $problems -join '; ' )." }
	if ( -not $change.Count ) { 'Every page already matches.'; return }
	$word = "descriptions $Channel"
	if ( ( Read-Host "Type '$word' to write $( $change.Count ) description(s) on Steam" ) -cne $word ) { 'Not written.'; return }

	$done = @()
	foreach ( $page in $change ) {
		$live = Read-Live $page.Id
		$backup = Save-Backup $page.Name $Channel $page.Id $live
		$null = [SteamPage]::Write( $page.Id, [NullString]::Value, $page.Text, -1, [NullString]::Value,
			[uint32[]] @(), [string[]] @(), [uint32[]] @(), [string[]] @(), 'Page text' )
		for ( $try = 1; ; $try++ ) {
			$now = Get-Flat ( Read-Live $page.Id ).Description
			if ( $now -ceq $page.Text -and $now.Contains( $link ) ) { break }
			if ( $try -ge 5 ) { throw "$( $page.Name ) $Channel`: Steam does not show the written text. Done before it: $( if ( $done ) { $done -join ', ' } else { 'none' } ). Old page: $( $backup.Folder )" }
			Start-Sleep -Seconds 3
		}
		$done += $page.Name
		"$( $page.Name ) $Channel`: written and read back (old page in $( $backup.Folder ))"
	}
	"Done: $( $done -join ', ' )"
}
finally { [SteamPage]::Close() }
