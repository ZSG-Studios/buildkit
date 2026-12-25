# The one list of what this tool may touch. Item numbers and channels come from tools/ReleaseRules.ps1; this
# adds where each item's text, pictures and project are. Dot-sourced by Workshop.ps1.

$WorkshopRoot = Split-Path -Parent $PSScriptRoot
. ( Join-Path $WorkshopRoot 'tools/ReleaseRules.ps1' )

# In upload order: Circuit before the turret that is wired with it. The dropped Extender is listed for status only, until
# its two items are gone.
# Page is the name of Docs/Workshop/<Page>.md and Docs/Icons/<Page>.
$WorkshopItems = [ordered]@{
	sandbox_extender = 'Extender'
	access           = 'Access'
	align            = 'Align'
	blueprint        = 'Blueprint'
	circuit          = 'Circuit'
	safeguard        = 'Safeguard'
	stack            = 'Stack'
	sign             = 'Sign'
	surface          = 'Surface'
	circuit_turret   = 'Kestrel'
}

# Numbers Steam gave new items, saved the moment they exist. ReleaseRules.ps1 stays the record.
$WorkshopIdFile = Join-Path $PSScriptRoot 'ids.json'

function Get-SavedIds {
	$saved = @{}
	if ( Test-Path -LiteralPath $WorkshopIdFile ) {
		foreach ( $entry in ( Get-Content -Raw -LiteralPath $WorkshopIdFile | ConvertFrom-Json ).PSObject.Properties ) { $saved[$entry.Name] = [long] $entry.Value }
	}
	return $saved
}

function Get-RecordedId( [string] $Name, [string] $Channel ) {
	if ( $Name -eq 'sandbox_extender' ) { return [long] $ReleaseExtender[$Channel].Item }
	return [long] $ReleaseItems[$Name][$Channel]
}

# The item's number, or 0 when there is none yet. Throws if the two records disagree.
function Get-ItemId( [string] $Name, [string] $Channel ) {
	$recorded = Get-RecordedId $Name $Channel
	$saved = [long] ( Get-SavedIds )["$Name $Channel"]
	if ( $recorded -and $saved -and $recorded -ne $saved ) { throw "$Name $Channel is item $recorded in ReleaseRules.ps1 and $saved in workshop/ids.json." }
	if ( $recorded ) { return $recorded }
	return $saved
}

function Save-ItemId( [string] $Name, [string] $Channel, [long] $Id ) {
	foreach ( $owner in Get-ReleaseOwners ) {
		if ( $owner.Item -eq $Id -and ( $owner.Name -ne $Name -or $owner.Channel -ne $Channel ) ) { throw "Item $Id already belongs to $( $owner.Name ) $( $owner.Channel )." }
	}
	$saved = Get-SavedIds
	$saved["$Name $Channel"] = $Id
	$saved | ConvertTo-Json | Set-Content -LiteralPath $WorkshopIdFile -Encoding ascii
}
