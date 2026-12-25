<#
.SYNOPSIS
Buildkit's two Workshop collections, through the signed-in Steam client. Shows only, unless -Apply.

.DESCRIPTION
Title, text, cover and the addons in order. Run it again after new addons are up: it puts them in at their place.
Only our own items go in, and only our own are ever taken out; anything else in a collection is left and shown.
Their numbers are in workshop/collections.json.

.EXAMPLE
workshop/Collections.ps1 -Channel Dev
#>
param( [ValidateSet( 'Dev', 'Release', 'Both' )] [string] $Channel = 'Both', [switch] $Apply )
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Items.ps1' )
. ( Join-Path $PSScriptRoot 'Page.ps1' )

# The order on the page. The turret and DarkRP Next stay out (user, 2026-12-24).
$order = [ordered]@{
	circuit          = 'Circuit', 'wire up buttons, lights, doors, cameras and chips.'
	access           = 'Access', 'keys, a lockpick, a hackpad and a camera tablet for your doors.'
	blueprint        = 'Blueprint', 'save a build and place it again on another map.'
	stack            = 'Stack', 'turn one prop into a row, stairs or a curve.'
	align            = 'Align', 'move, turn and mirror props with precision.'
	surface          = 'Surface', "change how a prop's material looks."
	sign             = 'Sign', 'put text screens in the world.'
	safeguard        = 'Safeguard', 'share your props safely and protect the server.'
}

# Every number that is one of ours, whatever its channel.
$ours = @( foreach ( $name in $WorkshopItems.Keys ) { foreach ( $side in 'Release', 'Dev' ) { $id = Get-ItemId $name $side; if ( $id ) { [uint64] $id } } } )

$idFile = Join-Path $PSScriptRoot 'collections.json'
$ids = @{}
if ( Test-Path -LiteralPath $idFile ) { ( Get-Content -Raw -LiteralPath $idFile | ConvertFrom-Json ).PSObject.Properties | ForEach-Object { $ids[$_.Name] = [uint64] $_.Value } }

Open-Steam
if ( -not ( 'SteamCollection' -as [type] ) ) { Add-Type -Path ( Join-Path $PSScriptRoot 'SteamCollection.cs' ) }
try {
	$me = [SteamPage]::SignedInUser()
	foreach ( $c in $( if ( $Channel -eq 'Both' ) { 'Dev', 'Release' } else { $Channel } ) ) {
		$dev = $c -eq 'Dev'
		$title = if ( $dev ) { '[DEV] Buildkit Collection' } else { 'Buildkit Collection' }
		"== $title"
		$want = @(); $lines = @(); $later = @()
		foreach ( $name in $order.Keys ) {
			$id = Get-ItemId $name $c
			if ( -not $id ) { $later += $order[$name][0]; continue }
			$live = Read-Live $id
			if ( $live.Owner -ne $me ) { throw "$name $c ($id) belongs to another Steam account than the signed-in one." }
			if ( $live.Visibility -ne 0 ) { $later += $order[$name][0]; continue }
			$want += [uint64] $id
			$lines += "[*][b]$( $order[$name][0] )[/b]: $( $order[$name][1] )"
			"  $( $want.Count ). $( $live.Title ) ($id)"
		}
		if ( $later ) { "  not up yet, so left out for now: $( $later -join ', ' )" }
		if ( -not $want.Count ) { throw 'nothing to put in.' }

		$intro = if ( $dev ) { "The development builds of the Buildkit addons, in one place. New things land here first and can still break." }
			else { 'All the Buildkit addons in one place: wire things up, copy and line up your builds, and look after your doors and props.' }
		$text = "$intro`n`n[list]`n$( $lines -join "`n" )`n[/list]"

		$id = $ids[$c]
		if ( $id ) {
			$page = Read-Live $id
			if ( $page.Owner -ne $me ) { throw "the collection $id belongs to another Steam account than the signed-in one." }
			$have = @( $page.Required )
			$mine = @( $have | Where-Object { $ours -contains $_ } )
			$other = @( $have | Where-Object { $ours -notcontains $_ } )
			$ordered = ( $mine -join ',' ) -eq ( $want -join ',' )
			"  live ($id): '$( $page.Title )', visibility $( $visibilities[$page.Visibility] ), $( $mine.Count ) of ours; title $( if ( $page.Title -ceq $title ) { 'same' } else { 'CHANGES' } ), text $( if ( ( Get-Flat $page.Description ) -ceq $text ) { 'same' } else { 'CHANGES' } ), addons and order $( if ( $ordered ) { 'right' } else { 'CHANGE' } )"
			$out = @( $mine | Where-Object { $want -notcontains $_ } )
			if ( $out ) { "  taken out: $( @( $out | ForEach-Object { "$_$( if ( @( $ReleaseExtender.Release.Item, $ReleaseExtender.Dev.Item ) -contains $_ ) { ' (the dropped Extender)' } )" } ) -join ', ' )" }
			$in = @( $want | Where-Object { $mine -notcontains $_ } )
			if ( $in ) { "  put in: $( $in -join ', ' )" }
			if ( $other ) { "  not ours, left alone: $( $other -join ', ' )" }
		}
		else { '  no collection yet: -Apply makes it' }
		if ( -not $Apply ) { $text; '  Nothing was written.'; continue }

		$word = "collection $c"
		if ( ( Read-Host "  Type '$word' to write it on Steam" ) -cne $word ) { '  Not written.'; continue }
		if ( -not $id ) {
			$id = [SteamCollection]::Create()
			$ids[$c] = $id
			$ids | ConvertTo-Json | Set-Content -LiteralPath $idFile -Encoding ascii   # saved at once, so a rerun never makes a second one
			"  created: $id"
			$mine = @(); $ordered = $false
		}
		if ( -not $ordered ) {
			foreach ( $child in $mine ) { [SteamPage]::RemoveRequired( $id, $child ) }
			foreach ( $child in $want ) { [SteamPage]::AddRequired( $id, $child ) }
		}
		$cover = Join-Path $PSScriptRoot "cover-$( if ( $dev ) { 'DEV' } else { 'Release' } ).jpg"
		$agreement = [SteamPage]::Write( $id, $title, $text, 0, $cover, [uint32[]] @(), [string[]] @(), [uint32[]] @(), [string[]] @(), 'Collection' )
		if ( $agreement ) { '  Steam asks you to accept its Workshop agreement.' }

		for ( $try = 1; $try -le 8; $try++ ) {
			$page = Read-Live $id
			$now = @( $page.Required | Where-Object { $ours -contains $_ } )
			$right = ( $now -join ',' ) -eq ( $want -join ',' ) -and ( Get-Flat $page.Description ) -ceq $text -and $page.Title -ceq $title
			if ( $right ) { break }
			Start-Sleep -Seconds 3
		}
		if ( -not $right ) { throw "$title ($id) does not read back as written: '$( $page.Title )', addons $( $now -join ', ' )." }
		"  written and read back: $( $now.Count ) addons in order"
		"  https://steamcommunity.com/sharedfiles/filedetails/?id=$id"
	}
}
finally { [SteamPage]::Close() }
