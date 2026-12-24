# Subscribing the signed-in Steam account to our own items. Dot-sourced by Workshop.ps1, after Items.ps1 and
# Page.ps1. Only numbers from ReleaseRules.ps1 and ids.json; nothing is ever unsubscribed.

# Steam's ItemState flags, in words.
function Get-StateText( [uint32] $state ) {
	if ( -not ( $state -band 1 ) ) { return 'not subscribed' }
	$words = @( 'subscribed' )
	if ( $state -band 16 ) { $words += 'downloading' } elseif ( $state -band 32 ) { $words += 'download waiting' }
	elseif ( $state -band 8 ) { $words += 'needs update' } elseif ( $state -band 4 ) { $words += 'downloaded' } else { $words += 'not downloaded' }
	return $words -join ', '
}

function Invoke-Subscribe( [string[]] $names, [string[]] $channels, [switch] $Apply ) {
	Open-Steam
	try {
		$items = foreach ( $name in $names ) {
			foreach ( $side in $channels ) {
				$id = Get-ItemId $name $side
				if ( $id ) { [pscustomobject]@{ Name = "$name $side"; Id = [uint64] $id } } else { "$name $side`: no item yet" | Out-Host }
			}
		}
		if ( -not $items ) { return }
		foreach ( $item in $items ) { "$( $item.Name ) ($( $item.Id )): $( Get-StateText ( [SteamPage]::ItemState( $item.Id ) ) )" }
		if ( -not $Apply ) { 'Nothing was changed.'; return }

		foreach ( $item in $items ) {
			if ( -not ( [SteamPage]::ItemState( $item.Id ) -band 1 ) ) {
				[SteamPage]::Subscribe( $item.Id )
				"$( $item.Name ) ($( $item.Id )): subscribed now"
			}
			# Asks Steam to fetch it now; false only means it has nothing to do.
			if ( ( [SteamPage]::ItemState( $item.Id ) -band 12 ) -ne 4 ) { $null = [SteamPage]::Download( $item.Id ) }
		}
		# Subscribed, installed, and nothing left to update or fetch.
		$until = ( Get-Date ).AddSeconds( 60 )
		do {
			$waiting = @( $items | Where-Object { ( [SteamPage]::ItemState( $_.Id ) -band 61 ) -ne 5 } )
			if ( -not $waiting.Count ) { break }
			[SteamPage]::Pump()
			Start-Sleep -Seconds 2
		} while ( ( Get-Date ) -lt $until )
		'After:'
		foreach ( $item in $items ) { "$( $item.Name ) ($( $item.Id )): $( Get-StateText ( [SteamPage]::ItemState( $item.Id ) ) )" }
		if ( $waiting.Count ) {
			$script:flagged = $true
			"PROBLEM: not downloaded after a minute: $( @( $waiting | ForEach-Object Name ) -join ', ' ). Steam carries on by itself."
		}
	}
	finally { [SteamPage]::Close() }
}
