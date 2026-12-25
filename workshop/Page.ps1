# An item's page: what the repository holds, what is live, and writing the difference. Dot-sourced by Workshop.ps1.

$maxPicture = 1MB
$maxDescription = 7999   # bytes of UTF-8; Steam's limit is 8000 with the ending zero
$maxTitle = 128
$formats = '.jpg', '.jpeg', '.png', '.gif'
$visibilities = 'public', 'friends', 'private', 'unlisted'   # Steam's numbers 0 to 3

# The Steam text of one page. Returns @{ Text; From }, or $null when the page has none.
function Get-PageText( [string] $page, [string] $channel ) {
	$path = Join-Path $WorkshopRoot "Docs/Workshop/$page.md"
	if ( -not ( Test-Path -LiteralPath $path ) ) { return $null }
	$text = [IO.File]::ReadAllText( $path ) -replace "`r`n", "`n"
	$found = @{}
	foreach ( $m in [regex]::Matches( $text, '(?ms)^## (?:Page description|Description)(?: \((release|DEV)\))?\s*\n+```text\n(.*?)\n```' ) ) {
		$key = if ( $m.Groups[1].Success ) { $m.Groups[1].Value.ToLower() } else { '' }
		$found[$key] = $m.Groups[2].Value
	}
	$want = $channel.ToLower()
	if ( $found.ContainsKey( $want ) ) { return @{ Text = $found[$want]; From = "$page.md ($want)" } }
	if ( $found.ContainsKey( '' ) ) { return @{ Text = $found['']; From = "$page.md" + $( if ( $channel -eq 'Dev' ) { ' (no DEV text: the same as release)' } ) } }
	return $null
}

# The title the release copy gets: the project's own, with [DEV] on the DEV channel.
function Get-Title( [string] $name, [string] $channel ) {
	if ( $name -eq 'sandbox_extender' ) { return $ReleaseExtender[$channel].Title }
	$project = Join-Path ( Get-ProjectFolder $WorkshopRoot $name ) "$name.sbproj"
	if ( -not ( Test-Path -LiteralPath $project ) ) { return $null }
	$title = ( Get-Content -Raw -LiteralPath $project | ConvertFrom-Json ).Title -replace '^\[DEV\] ', ''
	if ( $channel -eq 'Dev' ) { return "[DEV] $title" }
	return $title
}

function Get-Ordered( [string] $folder ) {
	if ( Test-Path -LiteralPath $folder ) { Get-ChildItem -LiteralPath $folder -File | Where-Object Name -notmatch '^\.|\.md$' | Sort-Object Name | ForEach-Object FullName }
}

# The dropped Extender's items: no addon may name either of them under Steam's "Required items".
function Get-ExtenderItems { @( $ReleaseExtender.Release.Item, $ReleaseExtender.Dev.Item | Where-Object { $_ } | ForEach-Object { [long] $_ } ) }

# What the repository wants on the page. A missing part is left as it is on Steam.
function Get-LocalPage( [string] $name, [string] $channel ) {
	$page = $WorkshopItems[$name]
	$side = if ( $channel -eq 'Dev' ) { 'dev' } else { 'release' }
	$local = @{ Title = Get-Title $name $channel; Description = $null; From = $null; Thumbnail = $null; Gallery = @(); GalleryExact = $false; Required = @(); Unwanted = @(); DropRequired = $false }
	if ( $name -ne 'sandbox_extender' ) { $local.Unwanted = @( Get-ExtenderItems ) }
	$text = Get-PageText $page $channel
	if ( $text ) { $local.Description = $text.Text; $local.From = $text.From }

	$pictures = Join-Path $PSScriptRoot "pictures/$name"
	$icon = if ( $name -eq 'sandbox_extender' ) { "Docs/Icons/Extender/$( if ( $channel -eq 'Dev' ) { 'DEV/' } )thumb-square.png" }
		else { "Docs/Icons/$page/$( if ( $channel -eq 'Dev' ) { 'DEV' } else { 'Release' } ).png" }
	foreach ( $folder in "$pictures/$side", $pictures ) {
		$own = Get-Ordered $folder | Where-Object { ( Split-Path -Leaf $_ ) -like 'thumbnail.*' } | Select-Object -First 1
		if ( $own ) { $local.Thumbnail = $own; break }
	}
	if ( -not $local.Thumbnail -and ( Test-Path -LiteralPath ( Join-Path $WorkshopRoot $icon ) ) ) { $local.Thumbnail = ( Resolve-Path -LiteralPath ( Join-Path $WorkshopRoot $icon ) ).Path }

	foreach ( $folder in "$pictures/$side/gallery", "$pictures/gallery" ) {
		$files = @( Get-Ordered $folder )
		if ( $files.Count ) { $local.Gallery = $files; break }
	}
	return $local
}

# A saved page, as -Backup gives it to restore.
function Get-SavedPage( [string] $folder, [long] $id ) {
	$from = ( Resolve-Path -LiteralPath $folder ).Path
	$saved = Get-Content -Raw -LiteralPath ( Join-Path $from 'page.json' ) | ConvertFrom-Json
	if ( [long] $saved.Item -ne $id ) { throw "$from is a backup of item $( $saved.Item ), not of $id." }
	# page.json is written before the pictures download. Restoring a backup that lost or never got one would remove
	# live pictures, so it has to hold every one it lists.
	$pictures = @( Get-Ordered ( Join-Path $from 'gallery' ) | Where-Object { $formats -contains [IO.Path]::GetExtension( $_ ).ToLower() } )
	$listed = @( $saved.Gallery | Where-Object { $_ -and $_.Type -eq 0 } ).Count
	if ( $pictures.Count -ne $listed ) { throw "$from is incomplete: it lists $listed gallery picture(s) and holds $( $pictures.Count )." }
	$thumbnail = Get-ChildItem -LiteralPath $from -Filter 'thumbnail.*' | Where-Object { $formats -contains $_.Extension.ToLower() } | Select-Object -First 1 -ExpandProperty FullName
	if ( $saved.PreviewUrl -and -not $thumbnail ) { throw "$from is incomplete: its thumbnail is missing." }
	return @{
		Title = $saved.Title
		Description = [IO.File]::ReadAllText( ( Join-Path $from 'description.txt' ) )
		From = $from
		Thumbnail = $thumbnail
		Gallery = $pictures
		# A saved gallery is the whole gallery: an empty one means the item had no pictures.
		GalleryExact = $true
		# A page saved while the Extender was required does not bring it back.
		Required = @( $saved.Required | Where-Object { $_ } | ForEach-Object { [long] $_ } | Where-Object { ( Get-ExtenderItems ) -notcontains $_ } )
		Unwanted = @()
		DropRequired = $false
	}
}

# What stops a write. One line per problem.
function Get-Problems( $local ) {
	if ( $local.Title -and [Text.Encoding]::UTF8.GetByteCount( $local.Title ) -gt $maxTitle ) { "title is over $maxTitle bytes" }
	if ( $null -ne $local.Description ) {
		$bytes = [Text.Encoding]::UTF8.GetByteCount( $local.Description )
		if ( $bytes -gt $maxDescription ) { "description is $bytes bytes; Steam takes $maxDescription" }
	}
	foreach ( $file in @( $local.Thumbnail ) + @( $local.Gallery ) | Where-Object { $_ } ) {
		$item = Get-Item -LiteralPath $file
		$short = $item.Name
		if ( $formats -notcontains $item.Extension.ToLower() ) { "$short is not jpg, png or gif"; continue }
		if ( $item.Length -ge $maxPicture ) { "$short is $( [math]::Round( $item.Length / 1KB ) ) KiB; the limit is under 1024 KiB"; continue }
		$head = New-Object byte[] 4
		$stream = [IO.File]::OpenRead( $file )
		try { $null = $stream.Read( $head, 0, 4 ) } finally { $stream.Dispose() }
		$real = ( $head[0] -eq 0xFF -and $head[1] -eq 0xD8 ) -or ( $head[0] -eq 0x89 -and $head[1] -eq 0x50 ) -or ( $head[0] -eq 0x47 -and $head[1] -eq 0x49 )
		if ( -not $real ) { "$short is not a picture inside" }
	}
}

function Open-Steam {
	$engine = [Environment]::GetEnvironmentVariable( 'FACEPUNCH_ENGINE', 'User' )
	if ( -not $engine ) { $engine = $env:FACEPUNCH_ENGINE }
	$dll = 'game/bin/win64', 'bin/win64' | ForEach-Object { Join-Path $engine $_ } | Where-Object { Test-Path -LiteralPath ( Join-Path $_ 'steam_api64.dll' ) } | Select-Object -First 1
	if ( -not $dll ) { throw "steam_api64.dll not found under '$engine' (FACEPUNCH_ENGINE)." }
	if ( -not ( 'SteamPage' -as [type] ) ) { Add-Type -Path ( Join-Path $PSScriptRoot 'SteamPage.cs' ) }
	[SteamPage]::Open( ( Resolve-Path -LiteralPath $dll ).Path )
}

function Read-Live( [long] $id ) {
	$live = [SteamPage]::Read( $id )
	if ( $live.Result -ne 1 ) { throw "Steam answers EResult $( $live.Result ) for item $id." }
	if ( $live.ConsumerApp -ne 590830 ) { throw "item $id is not an s&box Workshop item." }
	return $live
}

# The size Steam serves for a picture, without downloading it; 0 when it won't say.
function Get-LiveSize( [string] $url ) {
	if ( -not $url ) { return 0 }
	try { return [long] ( Invoke-WebRequest -Uri $url -Method Head -UseBasicParsing ).Headers['Content-Length'] } catch { return 0 }
}

function Get-Lines( [string] $text ) { if ( $null -eq $text ) { @() } else { @( ( $text -replace "`r`n", "`n" ).TrimEnd() -split "`n" ) } }
function Get-Flat( [string] $text ) { ( Get-Lines $text ) -join "`n" }
function Show-Picture( [string] $path ) { if ( $path ) { "$( Split-Path -Leaf $path ) ($( ( Get-Item -LiteralPath $path ).Length ) bytes)" } else { '(none)' } }
function Get-Game( $live ) { $tag = @( $live.Tags ) -like 'target_ident:*' | Select-Object -First 1; if ( $tag ) { $tag.Substring( 13 ) } else { '(no game tag)' } }
function Get-Updated( $live ) { ( [DateTime] '1970-01-01' ).AddSeconds( $live.Updated ).ToString( 'yyyy-MM-dd HH:mm' ) + ' UTC' }

# Where live and local differ, by part. Pictures are told apart by size: nothing is downloaded.
# A gallery picture's own name, without a DEV- or number prefix or the file type: DEV-03-lockpick.jpg is 'lockpick'.
function Get-PictureKey( [string] $file ) { [IO.Path]::GetFileNameWithoutExtension( $file ).ToLower() -replace '^(dev-)?(\d+-)?', '' }

# What a gallery write does, picture by picture. Ours replace the live picture of the same name or are added; every
# other live picture stays unless -RemoveOthers asks for it to go. A saved page is put back exactly, in its order.
function Get-GalleryPlan( $local, $gallery, $sizes ) {
	if ( -not ( $local.Gallery.Count -or $local.GalleryExact ) ) { return }
	$taken = @{}
	for ( $i = 0; $i -lt $local.Gallery.Count; $i++ ) {
		$at = -1
		if ( $local.GalleryExact ) { if ( $i -lt $gallery.Count ) { $at = $i } }
		else {
			$key = Get-PictureKey $local.Gallery[$i]
			for ( $j = 0; $j -lt $gallery.Count; $j++ ) { if ( -not $taken[$j] -and ( Get-PictureKey $gallery[$j].FileName ) -eq $key ) { $at = $j; break } }
		}
		if ( $at -lt 0 ) { @{ Mark = 'ADD'; File = $local.Gallery[$i]; Live = $null }; continue }
		$taken[$at] = $true
		$mark = if ( ( Get-Item -LiteralPath $local.Gallery[$i] ).Length -ne $sizes[$at] ) { 'REPLACE' } else { 'same size' }
		@{ Mark = $mark; File = $local.Gallery[$i]; Live = $gallery[$at] }
	}
	for ( $j = 0; $j -lt $gallery.Count; $j++ ) {
		if ( $taken[$j] ) { continue }
		@{ Mark = $( if ( $local.GalleryExact -or $RemoveOthers ) { 'REMOVE' } else { 'KEEP' } ); File = $null; Live = $gallery[$j] }
	}
}

# -Order: the live pictures in the order of our file names, then the live ones we have no file for, in their order.
# Steam has no call that moves a picture, so each slot that holds the wrong one gets its content replaced. One update,
# nothing removed in between, so the page is never without pictures.
function Get-OrderPlan( $local, $gallery, $sizes ) {
	$plan = @( Get-GalleryPlan $local $gallery $sizes )
	$target = @( $plan | Where-Object { $_.File } ) + @( $plan | Where-Object { $_.Mark -eq 'KEEP' } )
	for ( $i = 0; $i -lt $target.Count; $i++ ) {
		$step = $target[$i]
		$slot = if ( $i -lt $gallery.Count ) { $gallery[$i] }
		$from = -1
		for ( $j = 0; $j -lt $gallery.Count; $j++ ) { if ( $step.Live -and $gallery[$j].Index -eq $step.Live.Index ) { $from = $j } }
		$mark = if ( -not $slot ) { 'ADD' } elseif ( $from -eq $i -and ( -not $step.File -or $step.Mark -eq 'same size' ) ) { 'STAY' } else { 'WRITE' }
		@{ Mark = $mark; File = $step.File; Live = $step.Live; Slot = $slot; From = $from }
	}
	for ( $j = $target.Count; $j -lt $gallery.Count; $j++ ) { @{ Mark = 'REMOVE'; File = $null; Live = $gallery[$j]; Slot = $gallery[$j]; From = $j } }
}

function Compare-Page( $local, $live ) {
	$gallery = @( $live.Previews | Where-Object Type -eq 0 )
	$sizes = @( $gallery | ForEach-Object { Get-LiveSize $_.Url } )
	$ordered = [bool] ( $Order -and -not $local.GalleryExact -and $local.Gallery.Count )
	$plan = @( if ( $ordered ) { Get-OrderPlan $local $gallery $sizes } else { Get-GalleryPlan $local $gallery $sizes } )
	$thumbSize = Get-LiveSize $live.PreviewUrl
	$missing = @( $local.Required | Where-Object { $live.Required -notcontains [uint64] $_ } )
	# The Extender goes once the content on Steam is the Sandbox one, or when -Parts required names it: until then the
	# uploaded content still needs it.
	$unwanted = @( $local.Unwanted | Where-Object { $live.Required -contains [uint64] $_ } )
	$drop = @( if ( $local.DropRequired -or ( Get-Game $live ) -eq $ReleaseParent ) { $unwanted } )
	return @{
		LiveGallery = $gallery; Sizes = $sizes; Plan = $plan; ThumbSize = $thumbSize
		Missing = $missing; Drop = $drop; Held = @( $unwanted | Where-Object { $drop -notcontains $_ } ); required = [bool] ( $missing.Count -or $drop.Count ); Ordered = $ordered
		title = [bool] ( $local.Title -and $local.Title -cne $live.Title )
		description = ( $null -ne $local.Description -and ( Get-Flat $local.Description ) -cne ( Get-Flat $live.Description ) )
		thumbnail = [bool] ( $local.Thumbnail -and ( Get-Item -LiteralPath $local.Thumbnail ).Length -ne $thumbSize )
		gallery = [bool] ( $plan | Where-Object { $_.Mark -in 'ADD', 'REPLACE', 'REMOVE', 'WRITE' } )
	}
}

# The required items line of one page: what is there, what is added and what is taken off.
function Show-Required( $live, $diff ) {
	$line = "  required items now: $( if ( $live.Required.Count ) { $live.Required -join ', ' } else { '(none)' } )"
	if ( $diff.Missing.Count ) { $line += '; ADDS ' + ( $diff.Missing -join ', ' ) }
	if ( $diff.Drop.Count ) { $line += '; REMOVES ' + ( $diff.Drop -join ', ' ) + ' (the dropped Extender)' }
	if ( -not $diff.required ) { $line += '; no change' }
	$line
	if ( $diff.Held.Count ) { "    the Extender $( $diff.Held -join ', ' ) stays until this item's content is uploaded for $ReleaseParent; -Parts required removes it now" }
	if ( $diff.Drop.Count -and ( Get-Game $live ) -ne $ReleaseParent ) { "    NOTE: the content on Steam is still for $( Get-Game $live ); without the Extender it does not load until it is uploaded again" }
}

function Show-Change( $local, $live, $diff, [string[]] $parts ) {
	$skip = { param( $part ) if ( $parts -notcontains $part ) { ' (only shown: not in -Parts)' } }
	"  game: $( Get-Game $live ); visibility: $( $visibilities[$live.Visibility] ); last update: $( Get-Updated $live )"
	Show-Required $live $diff
	if ( $diff.title ) { "  title: CHANGES$( & $skip 'title' ): '$( $live.Title )' -> '$( $local.Title )'" } else { "  title: same ('$( $live.Title )')" }

	if ( $null -eq $local.Description ) { '  description: no text in the repository; left as it is' }
	elseif ( -not $diff.description ) { '  description: same' }
	else {
		"  description: CHANGES$( & $skip 'description' ) ($( [Text.Encoding]::UTF8.GetByteCount( $live.Description ) ) -> $( [Text.Encoding]::UTF8.GetByteCount( $local.Description ) ) bytes, from $( $local.From ))"
		$before = Get-Lines $live.Description
		$after = Get-Lines $local.Description
		foreach ( $line in $before ) { if ( $after -cnotcontains $line ) { "      - $line" } }
		foreach ( $line in $after ) { if ( $before -cnotcontains $line ) { "      + $line" } }
	}

	"  thumbnail now: $( if ( $live.PreviewUrl ) { "$( $diff.ThumbSize ) bytes, $( $live.PreviewUrl )" } else { '(none)' } )"
	"  thumbnail new: $( if ( -not $local.Thumbnail ) { 'no file; left as it is' } elseif ( $diff.thumbnail ) { "CHANGES$( & $skip 'thumbnail' ) to $( Show-Picture $local.Thumbnail )" } else { "same size as $( Show-Picture $local.Thumbnail ); taken as unchanged" } )"

	"  gallery now: $( if ( -not $diff.LiveGallery.Count ) { '(none)' } )"
	for ( $i = 0; $i -lt $diff.LiveGallery.Count; $i++ ) { "    $( $i + 1 ). $( $diff.LiveGallery[$i].FileName ) ($( $diff.Sizes[$i] ) bytes) $( $diff.LiveGallery[$i].Url )" }
	$videos = @( $live.Previews | Where-Object Type -ne 0 ).Count
	if ( $videos ) { "    and $videos video or other preview(s), never touched" }
	if ( -not $diff.Plan.Count ) { '  gallery new: no pictures in the repository; left as it is' }
	elseif ( $diff.Ordered ) {
		"  gallery new, in the order of our file names:$( if ( $diff.gallery ) { & $skip 'gallery' } else { ' unchanged' } )"
		$n = 0
		foreach ( $step in $diff.Plan ) {
			if ( $step.Mark -eq 'REMOVE' ) { "    REMOVE: live '$( $step.Live.FileName )'"; continue }
			$n++
			$what = if ( $step.File ) { Show-Picture $step.File } else { "live '$( $step.Live.FileName )', not in the repository" }
			$was = if ( $step.From -ge 0 ) { "now at $( $step.From + 1 )" } else { 'new' }
			"    $n. $( $step.Mark ): $what; $was"
		}
	}
	else {
		"  gallery new:$( if ( $diff.gallery ) { & $skip 'gallery' } )"
		foreach ( $step in $diff.Plan ) {
			if ( $step.Mark -eq 'ADD' ) { "    ADD: $( Show-Picture $step.File )" }
			elseif ( $step.File ) { "    $( $step.Mark ): live '$( $step.Live.FileName )' with $( Show-Picture $step.File )" }
			else { "    $( $step.Mark ): live '$( $step.Live.FileName )'" }
		}
		$kept = @( $diff.Plan | Where-Object { $_.Mark -eq 'KEEP' } ).Count
		if ( $kept ) { "    $kept live picture(s) not in the repository stay; -RemoveOthers removes them" }
	}
}

# Saves the live page before it is changed. Downloads its pictures; a failed download stops the change.
function Save-Backup( [string] $name, [string] $channel, [long] $id, $live ) {
	$folder = Join-Path $WorkshopRoot "Exports/Workshop/backup/$name-$channel-$( Get-Date -Format 'yyyyMMdd-HHmmss' )"
	$null = New-Item -ItemType Directory -Force ( Join-Path $folder 'gallery' )
	[IO.File]::WriteAllText( ( Join-Path $folder 'description.txt' ), $live.Description, [Text.UTF8Encoding]::new( $false ) )
	@{ Item = $id; Title = $live.Title; Visibility = $visibilities[$live.Visibility]; Tags = @( $live.Tags ); Required = @( $live.Required ); Saved = ( Get-Date -Format o ); PreviewUrl = $live.PreviewUrl; Gallery = @( $live.Previews ) } |
		ConvertTo-Json -Depth 4 | Set-Content -LiteralPath ( Join-Path $folder 'page.json' ) -Encoding UTF8

	function Save( [string] $url, [string] $base ) {
		$temp = "$base.part"
		Invoke-WebRequest -Uri $url -OutFile $temp -UseBasicParsing
		$head = [IO.File]::ReadAllBytes( $temp )
		if ( $head.Length -lt 4 ) { throw "Backup of $url is empty." }
		$extension = if ( $head[0] -eq 0x89 ) { '.png' } elseif ( $head[0] -eq 0x47 ) { '.gif' } else { '.jpg' }
		Move-Item -LiteralPath $temp -Destination "$base$extension"
		return "$base$extension"
	}

	$saved = @{ Folder = $folder; Thumbnail = $null; Gallery = @{} }
	if ( $live.PreviewUrl ) { $saved.Thumbnail = Save $live.PreviewUrl ( Join-Path $folder 'thumbnail' ) }
	$n = 0
	foreach ( $preview in $live.Previews | Where-Object Type -eq 0 ) {
		$n++
		# Steam sometimes gives no address for a picture. One of ours is in git; any other stops the change.
		if ( -not $preview.Url ) {
			$leaf = Split-Path -Leaf ( [string] $preview.FileName + " " ).Trim()
			if ( -not $leaf -or -not ( git -C $WorkshopRoot log -1 --format=%h -- "workshop/pictures/$name/gallery/$leaf" ) ) { throw "Steam gives no address for live picture $n ('$leaf'), and it is not in our history: no backup, so nothing is changed." }
			"  no backup of live '$leaf': Steam gives no address for it; our own copy is in git" | Out-Host
			continue
		}
		$saved.Gallery[[int] $preview.Index] = Save $preview.Url ( Join-Path $folder ( 'gallery/{0:d2}' -f $n ) )
	}
	return $saved
}

function Test-Same( [string] $a, [string] $b ) { $a -and $b -and ( Get-FileHash -LiteralPath $a ).Hash -eq ( Get-FileHash -LiteralPath $b ).Hash }

# Writes the chosen parts of one page, after a typed confirmation and a backup.
function Write-Page( [string] $name, [string] $channel, [long] $id, $local, $live, $diff, [string[]] $parts, [int] $visibility ) {
	if ( $live.Owner -ne [SteamPage]::SignedInUser() ) { throw 'not written: the signed-in Steam account does not own this item.' }
	$word = "$name $channel"
	if ( ( Read-Host "  Type '$word' to write this page on Steam" ) -cne $word ) { '  Not written.'; return }

	$backup = Save-Backup $name $channel $id $live
	"  old page saved in $( $backup.Folder )"

	$title = if ( $parts -contains 'title' -and $diff.title ) { $local.Title } else { $null }
	$description = if ( $parts -contains 'description' -and $diff.description ) { Get-Flat $local.Description } else { $null }
	# Sizes can match while pictures differ, so the backup is compared byte for byte.
	$thumbnail = if ( $parts -contains 'thumbnail' -and $local.Thumbnail -and -not ( Test-Same $local.Thumbnail $backup.Thumbnail ) ) { $local.Thumbnail } else { $null }
	$replaceAt = New-Object System.Collections.Generic.List[uint32]
	$replaceWith = New-Object System.Collections.Generic.List[string]
	$remove = New-Object System.Collections.Generic.List[uint32]
	$add = New-Object System.Collections.Generic.List[string]
	if ( $parts -contains 'gallery' -and $diff.Ordered ) {
		$n = 0
		foreach ( $step in $diff.Plan ) {
			if ( $step.Mark -eq 'REMOVE' ) { $remove.Add( $step.Live.Index ); continue }
			$n++
			$file = $step.File
			if ( -not $file ) {
				# A live picture without a file of ours moves too: from the backup, under its own name.
				$old = $backup.Gallery[[int] $step.Live.Index]
				$copy = Join-Path $backup.Folder "order/$n"
				$null = New-Item -ItemType Directory -Force $copy
				$leaf = if ( $step.Live.FileName ) { Split-Path -Leaf $step.Live.FileName } else { Split-Path -Leaf $old }
				$file = Join-Path $copy $leaf
				Copy-Item -LiteralPath $old -Destination $file
			}
			if ( -not $step.Slot ) { $add.Add( $file ) }
			elseif ( -not ( Test-Same $file $backup.Gallery[[int] $step.Slot.Index] ) ) { $replaceAt.Add( $step.Slot.Index ); $replaceWith.Add( $file ) }
		}
	}
	elseif ( $parts -contains 'gallery' -and ( $local.Gallery.Count -or $local.GalleryExact ) ) {
		foreach ( $step in $diff.Plan ) {
			if ( $step.Mark -eq 'REMOVE' ) { $remove.Add( $step.Live.Index ) }
			elseif ( $step.Mark -eq 'ADD' ) { $add.Add( $step.File ) }
			elseif ( $step.File -and -not ( Test-Same $step.File $backup.Gallery[[int] $step.Live.Index] ) ) { $replaceAt.Add( $step.Live.Index ); $replaceWith.Add( $step.File ) }
		}
	}
	if ( $visibility -eq $live.Visibility ) { $visibility = -1 }
	$changes = -not ( $null -eq $title -and $null -eq $description -and -not $thumbnail -and $visibility -lt 0 -and -not ( $replaceAt.Count -or $remove.Count -or $add.Count ) )
	if ( -not $changes -and -not $diff.required ) { '  Nothing to change.'; return }

	# [NullString] keeps a part that does not change from being sent as empty text.
	$agreement = $false
	if ( $changes ) { $agreement = [SteamPage]::Write( $id,
		$( if ( $null -eq $title ) { [NullString]::Value } else { $title } ),
		$( if ( $null -eq $description ) { [NullString]::Value } else { $description } ),
		$visibility,
		$( if ( $thumbnail ) { $thumbnail } else { [NullString]::Value } ),
		$replaceAt.ToArray(), $replaceWith.ToArray(), $remove.ToArray(), $add.ToArray(), 'Page text and pictures' ) }

	foreach ( $required in $diff.Missing ) { [SteamPage]::AddRequired( $id, $required ) }
	foreach ( $required in $diff.Drop ) { [SteamPage]::RemoveRequired( $id, $required ) }
	# Read back: what should be required, and what already was and was not taken off, has to be there; the rest gone.
	$expected = @( @( $local.Required ) + @( $live.Required ) | Where-Object { $_ -and $diff.Drop -notcontains $_ } )
	for ( $try = 1; $expected.Count -or $diff.Drop.Count; $try++ ) {
		$now = ( Read-Live $id ).Required
		$gone = @( $expected | Where-Object { $now -notcontains [uint64] $_ } )
		$still = @( $diff.Drop | Where-Object { $now -contains [uint64] $_ } )
		if ( -not $gone.Count -and -not $still.Count ) { "  required items on Steam: $( if ( $now.Count ) { $now -join ', ' } else { '(none)' } )"; break }
		if ( $try -ge 5 ) { throw "Steam's required items on item $id are not as written: missing '$( $gone -join ', ' )', still there '$( $still -join ', ' )'." }
		Start-Sleep -Seconds 3
	}
	'  WRITTEN.'
	if ( $diff.Ordered -and $parts -contains 'gallery' ) {
		# Read back: whether Steam shows the new order, and whether each slot took the new file's name.
		$want = @( $diff.Plan | Where-Object { $_.Mark -ne 'REMOVE' } | ForEach-Object { Get-PictureKey $( if ( $_.File ) { $_.File } else { $_.Live.FileName } ) } )
		Start-Sleep -Seconds 5
		$names = @( ( Read-Live $id ).Previews | Where-Object Type -eq 0 | ForEach-Object FileName )
		"  gallery on Steam now: $( $names -join ', ' )"
		if ( ( @( $names | ForEach-Object { Get-PictureKey $_ } ) -join '|' ) -cne ( $want -join '|' ) ) {
			"  CHECK THE PAGE: these names are not in the expected order ($( $want -join ', ' )). Do not write this gallery again before looking."
		}
	}
	if ( $agreement ) { "  Steam asks you to accept its Workshop agreement: https://steamcommunity.com/sharedfiles/filedetails/?id=$id" }
}
