<#
.SYNOPSIS
Buildkit's Workshop command line: what is live, page text and pictures, content uploads, restore.

.DESCRIPTION
Every command only shows unless -Apply is given. See workshop/README.md.

  status   live and local side by side, one line per item
  page     title, description, thumbnail, gallery and visibility of items, without uploading content. Every page write
           takes the dropped Extender off an addon's "Required items" once its content is for facepunch.sandbox;
           -Parts required does only that, at once
  update   upload one item's content with a change note, through the editor's own publisher
  all      update every item in order on one channel, stopping at the first error
  restore  put a saved page back
  subscribe  subscribe the signed-in Steam account to our own items

.EXAMPLE
workshop/Workshop.ps1 status
.EXAMPLE
workshop/Workshop.ps1 page -Name circuit -Channel Dev
#>
param(
	[Parameter( Mandatory, Position = 0 )][ValidateSet( 'status', 'page', 'update', 'all', 'restore', 'subscribe' )][string] $Command,
	[string] $Name = 'all',
	[ValidateSet( 'Release', 'Dev', 'Both' )][string] $Channel = 'Both',
	[switch] $Apply,
	# status and page: the repository's side only, without Steam.
	[switch] $Offline,
	# What page and restore write. The title only when named.
	[string[]] $Parts = @( 'description', 'thumbnail', 'gallery' ),
	# page, update, all: also remove live gallery pictures that are not in the repository. They stay otherwise.
	[switch] $RemoveOthers,
	# page: put the live gallery pictures in the order of our file names.
	[switch] $Order,
	# page: who can see the item. Never changed unless named.
	[ValidateSet( 'public', 'friends', 'private', 'unlisted' )][string] $Visibility,
	# update: the change note of this upload.
	[string] $Note,
	# update: allow making a new item when there is none yet.
	[switch] $New,
	# restore: a folder from Exports/Workshop/backup.
	[string] $Backup
)

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Items.ps1' )
. ( Join-Path $PSScriptRoot 'Page.ps1' )
. ( Join-Path $PSScriptRoot 'Update.ps1' )
. ( Join-Path $PSScriptRoot 'Restore.ps1' )
. ( Join-Path $PSScriptRoot 'All.ps1' )
. ( Join-Path $PSScriptRoot 'Subscribe.ps1' )

$Parts = @( $Parts -split ',' | ForEach-Object { $_.Trim().ToLower() } | Where-Object { $_ } )
foreach ( $part in $Parts ) { if ( 'title', 'description', 'thumbnail', 'gallery', 'required' -notcontains $part ) { throw "Unknown part '$part': title, description, thumbnail, gallery, required." } }
$onlyRequired = ($Parts -join ',') -eq 'required'
if ( $onlyRequired -and ( $Command -ne 'page' -or $Visibility ) ) { throw '-Parts required goes with page, without -Visibility.' }
if ( $Order -and ( $Command -ne 'page' -or $Parts -notcontains 'gallery' -or $Offline ) ) { throw '-Order goes with page and the gallery part, with Steam.' }
if ( $Apply -and $Offline ) { throw '-Apply needs Steam; it cannot run -Offline.' }
if ( $Apply -and $Command -eq 'status' ) { throw 'status never writes.' }
if ( $Name -ne 'all' -and -not $WorkshopItems.Contains( $Name ) ) { throw "Unknown item '$Name'. One of: $( @( $WorkshopItems.Keys ) -join ', ' ), all." }
# The dropped Extender's items are only looked at.
if ( $Name -eq 'sandbox_extender' -and $Command -ne 'status' ) { throw 'The Sandbox Extender is dropped: only status still shows its items.' }
$names = if ( $Name -eq 'all' ) { @( $WorkshopItems.Keys | Where-Object { $_ -ne 'sandbox_extender' -or $Command -eq 'status' } ) } else { @( $Name ) }
$channels = if ( $Channel -eq 'Both' ) { 'Release', 'Dev' } else { @( $Channel ) }

$wanted = if ( $Visibility ) { [array]::IndexOf( $visibilities, $Visibility.ToLower() ) } else { -1 }

# Set when a show command prints a PROBLEM line, so that it does not exit 0.
$flagged = $false

# subscribe, restore and all open Steam themselves.
if ( $Command -eq 'subscribe' ) {
	if ( $Offline ) { throw 'subscribe needs Steam; it cannot run -Offline.' }
	Invoke-Subscribe $names $channels -Apply:$Apply
	if ( $flagged ) { exit 1 }
	return
}
if ( $Command -eq 'restore' ) {
	$chosen = @{}
	if ( $PSBoundParameters.ContainsKey( 'Parts' ) ) { $chosen.Parts = $Parts }
	Invoke-Restore $names $Channel -Backup $Backup -Apply:$Apply -Offline:$Offline @chosen
	if ( $flagged ) { exit 1 }
	return
}

if ( $Command -in 'update', 'all' ) {
	if ( $Channel -eq 'Both' ) { throw "$Command takes one -Channel: Dev first, then Release." }
	if ( $Command -eq 'update' -and $Name -eq 'all' ) { throw "update takes one -Name; use 'all' for the whole list." }
	if ( $Command -eq 'all' ) {
		if ( $wanted -ge 0 ) { throw '-Visibility goes with page or update, one item at a time.' }
		Invoke-All $names $Channel -Apply:$Apply -New:$New -Note $Note -Offline:$Offline -Parts $Parts
	}
	else { Invoke-Update $names $Channel -Apply:$Apply -New:$New -Note $Note -Parts $Parts -visibility $wanted }
	if ( $flagged ) { exit 1 }
	return
}

if ( $wanted -ge 0 -and ( $Command -ne 'page' -or $Name -eq 'all' -or $Channel -eq 'Both' ) ) { throw '-Visibility goes with page, one -Name and one -Channel.' }

if ( -not $Offline ) { Open-Steam }
$failed = 0
$rows = @()
try {
	foreach ( $one in $names ) {
		foreach ( $side in $channels ) {
			try {
				$id = Get-ItemId $one $side
				$local = Get-LocalPage $one $side
				$local.DropRequired = $Parts -contains 'required'
				# Only the required item: the rest of the page is neither read from the repository nor written.
				if ( $onlyRequired ) { $local.Title = $null; $local.Description = $null; $local.Thumbnail = $null; $local.Gallery = @() }
				$problems = @( Get-Problems $local )
				$live = if ( $id -and -not $Offline ) { Read-Live $id }
				$diff = if ( $live ) { Compare-Page $local $live }

				if ( $Command -eq 'status' ) {
					$rows += [pscustomobject][ordered]@{
						Item = "$one $side"
						Id = $( if ( $id ) { $id } else { '-' } )
						Title = $( if ( $live ) { if ( $diff.title ) { 'differs' } else { 'same' } } else { '-' } )
						Text = $( if ( $live -and $null -ne $local.Description ) { if ( $diff.description ) { 'differs' } else { 'same' } } elseif ( $null -ne $local.Description ) { 'local' } else { 'none' } )
						Thumbnail = $( if ( $live -and $local.Thumbnail ) { if ( $diff.thumbnail ) { 'differs' } else { 'same size' } } elseif ( $local.Thumbnail ) { 'local' } else { 'no file' } )
						Gallery = "$( if ( $live ) { $diff.LiveGallery.Count } else { '-' } ) live, $( $local.Gallery.Count ) local"
						Required = $( if ( -not $live ) { '-' } elseif ( $diff.Drop.Count -or $diff.Held.Count ) { 'Extender' } elseif ( $live.Required.Count ) { $live.Required.Count } else { 'none' } )
						Visibility = $( if ( $live ) { $visibilities[$live.Visibility] } else { '-' } )
						Updated = $( if ( $live ) { Get-Updated $live } else { '-' } )
						Game = $( if ( $live ) { Get-Game $live } else { '-' } )
						Problems = $problems.Count
					}
					continue
				}

				"== $one $side$( if ( $id ) { " (item $id)" } else { ' (no item yet)' } )"
				foreach ( $problem in $problems ) { "  PROBLEM: $problem" }
				if ( $problems.Count ) { $flagged = $true }
				if ( -not $live ) {
					"  title:       $( $local.Title )"
					"  description: $( if ( $null -ne $local.Description ) { "$( [Text.Encoding]::UTF8.GetByteCount( $local.Description ) ) bytes from $( $local.From )" } else { 'no text in the repository' } )"
					"  thumbnail:   $( Show-Picture $local.Thumbnail )"
					"  gallery:     $( if ( $local.Gallery.Count ) { ( $local.Gallery | ForEach-Object { Show-Picture $_ } ) -join ', ' } else { '(no pictures: left as it is)' } )"
					continue
				}

				if ( $onlyRequired ) {
					Show-Required $live $diff
					if ( -not $diff.required -and -not $problems.Count ) { continue }
				}
				else { Show-Change $local $live $diff $Parts }
				if ( $wanted -ge 0 -and $wanted -ne $live.Visibility ) { "  visibility: CHANGES to $( $visibilities[$wanted] )" }
				if ( -not $Apply ) { '  Nothing was written.'; continue }
				if ( $problems.Count ) { throw 'not written: fix the problems above first.' }
				Write-Page $one $side $id $local $live $diff $Parts $wanted
			}
			catch {
				$failed++
				"== $one $side FAILED: $( $_.Exception.Message )"
				if ( $Apply ) { throw 'Stopped at the first error.' }
			}
		}
	}
}
finally {
	if ( -not $Offline ) { [SteamPage]::Close() }
}

if ( $rows.Count ) {
	$rows | Format-Table -AutoSize | Out-String -Width 200
	'Problems are listed by: workshop/Workshop.ps1 page -Name <item> -Offline'
}
if ( $failed -or $flagged ) { exit 1 }
