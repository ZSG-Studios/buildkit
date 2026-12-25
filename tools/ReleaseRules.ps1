# Names and Workshop items of the release copies, and the one way the release scripts edit a .sbproj.
# Dot-sourced. Numbers are from Docs/Workshop/Publishing.md; 0 means the item does not exist yet.

# What both channels load in.
$ReleaseParent = 'facepunch.sandbox'

# The dropped Extender's two items. Only for status, and for taking them off pages and collections, until they are gone.
$ReleaseExtender = @{
	Release = @{ Ident = 'sandbox_extender'; Title = 'Sandbox Extender'; Item = 3862534806L }
	Dev     = @{ Ident = 'sandbox_extender_dev'; Title = '[DEV] Sandbox Extender'; Item = 3862505330L }
}
$ReleaseOrg = 'zsg'

$ReleaseItems = [ordered]@{
	access         = @{ Release = 3860442624L; Dev = 3860469667L }
	align          = @{ Release = 3858907548L; Dev = 3860466968L }
	blueprint      = @{ Release = 3858906846L; Dev = 3860467821L }
	circuit        = @{ Release = 3858906407L; Dev = 3860468182L }
	safeguard      = @{ Release = 3860503892L; Dev = 3860503645L }
	stack          = @{ Release = 3858907174L; Dev = 3860469287L }
	sign           = @{ Release = 3862537669L; Dev = 3862526763L }
	surface        = @{ Release = 3862537151L; Dev = 3862525154L }
	circuit_turret = @{ Release = 3860449104L; Dev = 3860470050L }
}

function Get-ProjectFolder( [string] $Root, [string] $Name ) {
	# The turret is its own checkout beside this one; in a folder of copies it sits with the others.
	$inside = Join-Path $Root $Name
	if ( $Name -eq 'circuit_turret' -and -not ( Test-Path -LiteralPath $inside ) ) { return Join-Path ( Split-Path -Parent $Root ) $Name }
	return $inside
}

# Every item number with what it belongs to.
function Get-ReleaseOwners {
	foreach ( $name in $ReleaseItems.Keys ) {
		foreach ( $channel in 'Release', 'Dev' ) { if ( $ReleaseItems[$name][$channel] ) { [pscustomobject]@{ Item = $ReleaseItems[$name][$channel]; Name = $name; Channel = $channel } } }
	}
	foreach ( $channel in 'Release', 'Dev' ) { if ( $ReleaseExtender[$channel].Item ) { [pscustomobject]@{ Item = $ReleaseExtender[$channel].Item; Name = 'sandbox_extender'; Channel = $channel } } }
}

# Throws unless this number may go into this project's copy of this channel. 0 is a new item.
function Assert-ReleaseItem( [long] $Item, [string] $Name, [string] $Channel, [long] $Recorded ) {
	if ( $Item ) {
		foreach ( $owner in Get-ReleaseOwners ) {
			if ( $owner.Item -eq $Item -and ( $owner.Name -ne $Name -or $owner.Channel -ne $Channel ) ) {
				throw "$Name $Channel refused: item $Item is the $( $owner.Channel ) item of $( $owner.Name )."
			}
		}
	}
	if ( $Recorded -and $Item -ne $Recorded ) { throw "$Name $Channel refused: its item is $Recorded, not $Item." }
}

function Get-ProjectItem( [string] $Path ) {
	$match = [regex]::Match( [IO.File]::ReadAllText( $Path ), '"WorkshopId"\s*:\s*(\d+)' )
	if ( $match.Success ) { return [long] $match.Groups[1].Value }
	return 0L
}

# Replaces one string or number value and nothing else, keeping the file's layout and byte order mark.
function Set-ProjectValue( [string] $Path, [string] $Key, $Value ) {
	$bytes = [IO.File]::ReadAllBytes( $Path )
	$bom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
	$text = [IO.File]::ReadAllText( $Path )
	$number = $Value -is [long] -or $Value -is [int]
	$form = if ( $number ) { '\d+' } else { '"(?:[^"\\]|\\.)*"' }
	$found = [regex]::Matches( $text, "(`"$Key`"\s*:\s*)$form" )
	$written = if ( $number ) { "$Value" } else { '"' + ( "$Value" -replace '\\', '\\' -replace '"', '\"' ) + '"' }
	if ( $found.Count -eq 1 ) {
		$at = $found[0].Index + $found[0].Groups[1].Length
		$text = $text.Remove( $at, $found[0].Index + $found[0].Length - $at ).Insert( $at, $written )
	}
	elseif ( $found.Count -eq 0 -and $Key -eq 'WorkshopId' ) {
		$metadata = [regex]::Match( $text, '"Metadata"\s*:\s*\{(\r?\n)(\s*)' )
		if ( -not $metadata.Success ) { throw "$Path has no Metadata to put $Key in." }
		$text = $text.Insert( $metadata.Index + $metadata.Length, "`"$Key`": $written,$( $metadata.Groups[1].Value )$( $metadata.Groups[2].Value )" )
	}
	else { throw "$Path holds $( $found.Count ) values named $Key; expected one." }
	$null = $text | ConvertFrom-Json
	[IO.File]::WriteAllText( $Path, $text, [Text.UTF8Encoding]::new( $bom ) )
}
