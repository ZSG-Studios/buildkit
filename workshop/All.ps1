# The whole list on one channel: each item's content, then its page. Dot-sourced by Workshop.ps1, after Items.ps1,
# Page.ps1 and Update.ps1.

# What the page parts hold now, so a second run can tell an unchanged page without trusting picture sizes alone.
function Get-PageStamp( $local, [string[]] $parts, [long] $id ) {
	"item $id"
	if ( $parts -contains 'title' ) { "title $( $local.Title )" }
	if ( $parts -contains 'description' -and $null -ne $local.Description ) { "description $( Get-Flat $local.Description )" }
	if ( $parts -contains 'thumbnail' -and $local.Thumbnail ) { "thumbnail $( ( Get-FileHash -LiteralPath $local.Thumbnail ).Hash )" }
	if ( $parts -contains 'gallery' ) { foreach ( $file in $local.Gallery ) { "gallery $( ( Get-FileHash -LiteralPath $file ).Hash )" } }
}

function Test-Stamp( [string] $path, $stamp ) {
	( Test-Path -LiteralPath $path ) -and ( ( Get-Content -LiteralPath $path ) -join "`n" ) -ceq ( ( @( $stamp ) -join "`n" ) -replace "`r`n", "`n" )
}

# Uploaded before from exactly the code that is there now. Uncommitted files never count as uploaded.
function Test-Uploaded( [string] $name, [string] $channel, [long] $id ) {
	if ( -not $id ) { return $false }
	$copy = Get-Copy $name $channel
	try { $stamp = @( Get-SourceStamp $copy -Clean ) } catch { return $false }
	Test-Stamp ( Join-Path $WorkshopRoot "Exports\Workshop\uploaded-$name-$channel.txt" ) ( @( "item $id" ) + $stamp )
}

# In the order of $names (Items.ps1 puts the Extender first). Stops at the first error and says what is done and
# what is not. Both steps ask before they write; an upload opens the editor it needs on that item's copy.
function Invoke-All( [string[]] $names, [Parameter( Mandatory )][ValidateSet( 'Release', 'Dev' )][string] $channel,
	[switch] $Apply, [string] $Note, [switch] $New, [switch] $Offline,
	[string[]] $Parts = @( 'description', 'thumbnail', 'gallery' ) ) {
	if ( $Apply -and -not $Note ) { throw '-Apply needs -Note: the change note of the uploads.' }
	if ( $Apply -and $Offline ) { throw '-Apply needs Steam; it cannot run -Offline.' }

	$upload = @( $names | Where-Object { -not ( Test-Uploaded $_ $channel ( Get-ItemId $_ $channel ) ) } )
	if ( $upload.Count ) { Build-Copies $upload $channel }
	$null = New-Item -ItemType Directory -Force ( Join-Path $WorkshopRoot 'Exports\Workshop' )

	$done = New-Object System.Collections.Generic.List[string]
	foreach ( $name in $names ) {
		$step = 'content'
		try {
			$id = Get-ItemId $name $channel
			$local = Get-LocalPage $name $channel
			"== $name $channel$( if ( $id ) { " (item $id)" } else { ' (NEW item)' } )"

			if ( $upload -notcontains $name ) { '  content: already uploaded from this code' }
			else {
				$copy = Get-Copy $name $channel
				$problems = @( Get-CopyProblems $name $channel $copy ) + @( Get-Problems $local )
				foreach ( $problem in $problems ) { "  PROBLEM: $problem" }
				if ( @( $problems | Where-Object { $_ -notlike 'no copy at *' } ).Count ) { $script:flagged = $true }
				if ( -not $Apply ) { '  content: would be uploaded' }
				else {
					if ( $problems.Count ) { throw 'fix the problems above.' }
					if ( -not $id -and -not $New ) { throw 'it has no item yet; -New makes one.' }
					Publish-Item $name $channel $copy $Note
					$id = Get-ItemId $name $channel
					@( "item $id" ) + @( Get-SourceStamp $copy -Clean ) | Set-Content -LiteralPath ( Join-Path $WorkshopRoot "Exports\Workshop\uploaded-$name-$channel.txt" ) -Encoding UTF8
				}
			}

			# The page comes after the content: an upload replaces the title.
			$step = 'page'
			if ( -not $id -or $Offline ) { "  page: not compared ($( if ( $Offline ) { '-Offline' } else { 'no item yet' } ))"; continue }
			$stampFile = Join-Path $WorkshopRoot "Exports\Workshop\page-$name-$channel.txt"
			$stamp = @( Get-PageStamp $local $Parts $id )
			Open-Steam
			try {
				$live = Read-Live $id
				$diff = Compare-Page $local $live
				$differs = @( @( $Parts ) + 'required' | Where-Object { $diff[$_] } )
				if ( -not $differs.Count -and ( Test-Stamp $stampFile $stamp ) ) { '  page: already up to date' }
				else {
					$problems = @( Get-Problems $local )
					Show-Change $local $live $diff $Parts
					if ( -not $Apply ) { '  Nothing was written.' }
					else {
						if ( $problems.Count ) { throw "fix the page's problems: $( $problems -join '; ' )." }
						Write-Page $name $channel $id $local $live $diff $Parts -1 | Tee-Object -Variable said
						if ( $said -contains '  Not written.' ) { throw 'not confirmed.' }
						$stamp | Set-Content -LiteralPath $stampFile -Encoding UTF8
					}
				}
			}
			finally { [SteamPage]::Close() }
			if ( $Apply ) { $done.Add( $name ) }
		}
		catch {
			$left = @( $names | Where-Object { $done -notcontains $_ } )
			"== $name $channel FAILED at its $($step): $( $_.Exception.Message )"
			"Done: $( if ( $done.Count ) { $done -join ', ' } else { 'none' } )"
			"Not done: $( $left -join ', ' )"
			throw "all stopped at $name $channel."
		}
	}
	if ( $Apply ) { "Done: $( $done -join ', ' )" } else { 'Nothing was uploaded or written.' }
}
