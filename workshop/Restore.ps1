# Putting a saved page back. Dot-sourced by Workshop.ps1, after Items.ps1 and Page.ps1.
# The backups are the folders Save-Backup writes: Exports/Workshop/backup/<item>-<Release|Dev>-<yyyyMMdd-HHmmss>.

# Without -Backup, lists the saved pages. With one, shows how the live page differs from it, and with -Apply puts
# title, description, thumbnail and gallery back. Write-Page asks first and saves the present page before writing.
# Visibility is never changed.
function Invoke-Restore( [string[]] $names, [string] $channel = 'Both', [string] $Backup, [switch] $Apply, [switch] $Offline,
	[string[]] $Parts = @( 'title', 'description', 'thumbnail', 'gallery' ) ) {
	$root = Join-Path $WorkshopRoot 'Exports/Workshop/backup'
	$pattern = '^(.+)-(Release|Dev)-\d{8}-\d{6}$'

	if ( -not $Backup ) {
		if ( $Apply ) { throw '-Apply needs -Backup: a folder from the list.' }
		$found = 0
		foreach ( $folder in @( Get-ChildItem -LiteralPath $root -Directory -ErrorAction SilentlyContinue | Sort-Object Name ) ) {
			if ( $folder.Name -notmatch $pattern ) { continue }
			$name, $side = $Matches[1], $Matches[2]
			if ( $names -notcontains $name -or ( $channel -ne 'Both' -and $channel -ne $side ) ) { continue }
			$json = Join-Path $folder.FullName 'page.json'
			if ( -not ( Test-Path -LiteralPath $json ) ) { continue }
			$saved = Get-Content -Raw -LiteralPath $json | ConvertFrom-Json
			$pictures = @( Get-Ordered ( Join-Path $folder.FullName 'gallery' ) ).Count
			"$( $folder.Name ): item $( $saved.Item ), '$( $saved.Title )', $pictures gallery picture(s)"
			$found++
		}
		if ( -not $found ) { "No saved pages for these items in $root." }
		return
	}

	$path = if ( Test-Path -LiteralPath $Backup ) { $Backup } else { Join-Path $root $Backup }
	if ( -not ( Test-Path -LiteralPath ( Join-Path $path 'page.json' ) ) ) { throw "$Backup is not a saved page." }
	$leaf = Split-Path -Leaf ( Resolve-Path -LiteralPath $path ).Path
	if ( $leaf -notmatch $pattern ) { throw "$leaf does not say which item and channel it is: <item>-<Release|Dev>-<date>-<time>." }
	$name, $side = $Matches[1], $Matches[2]
	if ( -not $WorkshopItems.Contains( $name ) ) { throw "$leaf is not one of our items." }
	if ( $names -notcontains $name -or ( $channel -ne 'Both' -and $channel -ne $side ) ) { throw "$leaf is $name $side, not what -Name and -Channel say." }

	$id = Get-ItemId $name $side
	if ( -not $id ) { throw "$name $side has no item." }
	$saved = Get-SavedPage $path $id
	$problems = @( Get-Problems $saved )
	"== $name $side (item $id), saved page $leaf"
	foreach ( $problem in $problems ) { "  PROBLEM: $problem" }
	if ( $problems.Count ) { $script:flagged = $true }
	if ( $Offline ) {
		if ( $Apply ) { throw '-Apply needs Steam; it cannot run -Offline.' }
		"  title: $( $saved.Title )"
		"  description: $( [Text.Encoding]::UTF8.GetByteCount( $saved.Description ) ) bytes"
		"  thumbnail: $( Show-Picture $saved.Thumbnail )"
		"  gallery: $( $saved.Gallery.Count ) picture(s)"
		"  required items (added if missing, none removed): $( if ( $saved.Required.Count ) { $saved.Required -join ', ' } else { '(none saved)' } )"
		return
	}

	Open-Steam
	try {
		$live = Read-Live $id
		$diff = Compare-Page $saved $live
		Show-Change $saved $live $diff $Parts
		if ( -not $Apply ) { '  Nothing was written.'; return }
		if ( $problems.Count ) { throw 'not written: fix the problems above first.' }
		Write-Page $name $side $id $saved $live $diff $Parts -1
	}
	finally { [SteamPage]::Close() }
}
