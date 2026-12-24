# Uploading content. Dot-sourced by Workshop.ps1.
# The release copies come from tools/New-AddonRelease.ps1 and New-ExtenderRelease.ps1; the upload itself is the
# editor's own publisher (Editor.ProjectPublisher), run through sbox-cli in an editor opened on the copy. Everything
# goes through the Steam client that is signed in on this PC; there is no login or key of our own.
. ( Join-Path $PSScriptRoot '..\tools\Harness.ps1' )

# The copy of one item: its folder, its project file and the folders of ours it was made from.
function Get-Copy( [string] $name, [string] $channel ) {
	$suffix = if ( $channel -eq 'Dev' ) { 'Dev' } else { '' }
	if ( $name -eq 'sandbox_extender' ) {
		$folder = Join-Path $WorkshopRoot "Exports\ExtenderPublish$suffix"
		$sources = @( 'extender' ) + @( $ReleaseItems.Keys | Where-Object { $_ -ne 'circuit_turret' } ) | ForEach-Object { Join-Path $WorkshopRoot $_ }
		$out = $folder
	}
	else {
		$out = Join-Path $WorkshopRoot "Exports\AddonPublish$suffix"
		$folder = Join-Path $out $name
		$sources = @( Get-ProjectFolder $WorkshopRoot $name )
	}
	return @{ Out = $out; Folder = $folder; Project = Join-Path $folder "$name.sbproj"; Sources = $sources; Stamp = Join-Path $WorkshopRoot "Exports\Workshop\built-$name-$channel.txt" }
}

# The last commit of each source folder, or its newest file where it is not under git. -Clean also refuses
# uncommitted files.
function Get-SourceStamp( $copy, [switch] $Clean ) {
	foreach ( $source in $copy.Sources ) {
		$name = Split-Path -Leaf $source
		$inside = $source
		while ( $inside -and -not ( Test-Path -LiteralPath ( Join-Path $inside '.git' ) ) ) { $inside = Split-Path -Parent $inside }
		if ( -not $inside ) {
			$newest = Get-ChildItem -LiteralPath $source -Recurse -File | Where-Object FullName -notmatch '\\(\.sbox|obj|bin)\\' | Sort-Object LastWriteTimeUtc | Select-Object -Last 1
			"$name $( $newest.LastWriteTimeUtc.Ticks )"
			continue
		}
		if ( $Clean -and ( git -C $source status --porcelain -- . ) ) { throw "$source has uncommitted changes: commit them, then build again." }
		"$name $( git -C $source log -1 --format=%H -- . )"
	}
}

function Get-Editors( [string] $path ) {
	@( Get-CimInstance Win32_Process -Filter "Name like 'sbox-dev%'" | Where-Object { $_.CommandLine -and $_.CommandLine.Replace( '/', '\' ).IndexOf( $path, [StringComparison]::OrdinalIgnoreCase ) -ge 0 } )
}

function Get-Cli {
	$cli = Get-SboxCli
	if ( -not ( Test-Path -LiteralPath $cli ) ) { throw "sbox-cli.exe not found: $cli" }
	return $cli
}

function Invoke-Script( [string] $file, [hashtable] $arguments ) {
	$list = @( '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ( Join-Path $WorkshopRoot $file ) )
	foreach ( $key in $arguments.Keys ) { $list += "-$key", $arguments[$key] }
	& powershell $list | ForEach-Object { "    $_" }
	if ( $LASTEXITCODE ) { throw "$file failed." }
}

# Builds the copies the named items need, unless an editor is open in them: a rebuild would pull the files away.
# Showing changes nothing, so without the caller's -Apply nothing is built.
function Build-Copies( [string[]] $names, [string] $channel, [bool] $write = $Apply ) {
	if ( -not $write ) { return }
	$wanted = @()
	$addons = @( $names | Where-Object { $_ -ne 'sandbox_extender' } )
	if ( $names -contains 'sandbox_extender' ) { $wanted += 'sandbox_extender' }
	if ( $addons.Count ) { $wanted += $addons[0] }
	foreach ( $name in $wanted ) {
		$copy = Get-Copy $name $channel
		if ( Get-Editors ( $copy.Out + '\' ) ) { "  an editor is open in $( $copy.Out ): the copy there is checked, not rebuilt"; continue }
		if ( $name -eq 'sandbox_extender' ) {
			$arguments = @{ Channel = $channel }
			$id = Get-ItemId $name $channel
			if ( $id ) { $arguments.WorkshopId = $id }
			Invoke-Script 'tools/New-ExtenderRelease.ps1' $arguments
			$built = @( $name )
		}
		else {
			Invoke-Script 'tools/New-AddonRelease.ps1' @{ Channel = $channel }
			$built = @( $ReleaseItems.Keys )
		}
		$null = New-Item -ItemType Directory -Force ( Join-Path $WorkshopRoot 'Exports\Workshop' )
		foreach ( $one in $built ) {
			$made = Get-Copy $one $channel
			Get-SourceStamp $made | Set-Content -LiteralPath $made.Stamp -Encoding ascii
		}
	}
}

# What stops an upload of one built copy. One line per problem.
function Get-CopyProblems( [string] $name, [string] $channel, $copy ) {
	if ( -not ( Test-Path -LiteralPath $copy.Project ) ) { "no copy at $( $copy.Project )"; return }
	$json = Get-Content -Raw -LiteralPath $copy.Project | ConvertFrom-Json
	$held = Get-ProjectItem $copy.Project
	$id = Get-ItemId $name $channel
	if ( $held -ne $id ) { "the copy names item $held; this item is $id" }
	if ( $name -ne 'sandbox_extender' ) {
		$parent = "$ReleaseOrg.$( $ReleaseExtender[$channel].Ident )"
		if ( $json.Metadata.ParentPackage -ne $parent ) { "the copy loads in '$( $json.Metadata.ParentPackage )', not $parent" }
	}
	$found = & powershell -NoProfile -ExecutionPolicy Bypass -File ( Join-Path $WorkshopRoot 'tools/Check-SandboxAssets.ps1' ) -Folder $copy.Folder 2>&1
	if ( $LASTEXITCODE ) { "Sandbox files in the copy (tools/Check-SandboxAssets.ps1): $( @( $found )[-1] )" }
	if ( -not ( Test-Path -LiteralPath $copy.Stamp ) -or ( Get-Content -LiteralPath $copy.Stamp ) -join ';' -cne ( @( Get-SourceStamp $copy ) -join ';' ) ) { 'the copy was not built by this tool from the code as it is now (-Apply rebuilds it when no editor is open in it)' }
}

# The upload, as the editor's Publish window does it.
function Get-PublishCode( [string] $project, [long] $id, [string] $note, [string] $thumbnail, [int] $visibility = -1 ) {
	$quote = { param( $text ) '@"' + ( $text -replace '"', '""' ) + '"' }
	@"
var project = Project.Current;
var expected = System.IO.Path.GetFullPath( $( & $quote $project ) );
if ( project is null || !string.Equals( System.IO.Path.GetFullPath( project.ConfigFilePath ), expected, StringComparison.OrdinalIgnoreCase ) )
	throw new Exception( "This editor is not open on " + expected );
if ( Game.IsPlaying ) throw new Exception( "The editor is in play mode." );
// Addons with the org "local" go to the Workshop only and need no organisation.
if ( project.Config.Org != "local" && !Editor.EditorUtility.Account.IsMember( project.Config.Org ) ) throw new Exception( "The Steam account signed in here is not a member of " + project.Config.Org + "." );

// The engine's own compile, with its whitelist; it throws when the code does not build.
var built = await Editor.EditorUtility.Projects.Compile( project, x => { } );

var publisher = await Editor.ProjectPublisher.FromProject( project, cancel: cancellationToken );
if ( built is not null && built.Length > 0 )
{
	var names = built.Select( x => x.Compiler.AssemblyName ).ToList();
	await publisher.AddFile( System.Text.Json.JsonSerializer.Serialize( names, new System.Text.Json.JsonSerializerOptions { WriteIndented = true } ), ".bin/manifest.json" );
	foreach ( var a in built )
	{
		await publisher.AddFile( a.XmlDocumentation, $".bin/{a.Compiler.AssemblyName}.xml" );
		await publisher.AddFile( a.Archive.Serialize(), $".bin/{a.Compiler.AssemblyName}.cll" );
	}
}
publisher.SetWorkshopItem( ${id}UL );
publisher.SetChangeDetails( $( & $quote $note ), null );

if ( $id == 0 )
{
	// A failed first upload can leave an item behind: never make a second one with the same title.
	var mine = await Editor.ProjectPublisher.GetPublishedWorkshopItemsAsync( project.Config.Type );
	var twin = mine.FirstOrDefault( x => x.Title == project.Config.Title );
	if ( twin is not null ) throw new Exception( "Steam already has your item " + twin.Id + " with this title. Record its number instead of making a new one." );
}

$( if ( $id -eq 0 -and $thumbnail ) { "await publisher.SetThumbnail( await System.IO.File.ReadAllBytesAsync( $( & $quote $thumbnail ) ) );" } )
$( if ( $visibility -ge 0 ) { "publisher.SetWorkshopVisibility( (Sandbox.Storage.Visibility)$visibility );" } )
await publisher.PrePublish( cancellationToken );
if ( publisher.MissingFileCount > 0 && !publisher.HasWorkshopUpload ) await publisher.UploadFiles();
await publisher.Publish( cancel: cancellationToken );
return new { Item = publisher.WorkshopTargetItemId, Files = publisher.WorkshopFileCount, Warning = publisher.WorkshopWarning };
"@
}

# Opens an editor on a copy without taking focus, and waits until it answers.
function Open-CopyEditor( [string] $project ) {
	$engine = Split-Path -Parent ( Split-Path -Parent ( Split-Path -Parent ( Get-Cli ) ) )
	$env:FACEPUNCH_ENGINE = $engine
	$started = Start-HarnessWindow ( Join-Path $engine 'sbox-dev.exe' ) "-project `"$project`" -mcp"
	"  editor $started opening on $project" | Out-Host
	$ErrorActionPreference = 'Continue'
	for ( $i = 0; $i -lt 60; $i++ ) {
		if ( -not ( Get-Process -Id $started -ErrorAction SilentlyContinue ) ) { break }
		& ( Get-Cli ) --connect $started --call editor_status *> $null
		if ( $LASTEXITCODE -eq 0 ) { return $started }
		Start-Sleep -Seconds 10
	}
	throw "the editor on $project did not answer (process $started)."
}

function Close-CopyEditor( [int] $editor ) {
	$ErrorActionPreference = 'Continue'
	& ( Get-Cli ) --connect $editor --call instance_console_command '{\"command\":\"quit\"}' *> $null
	for ( $i = 0; $i -lt 30 -and ( Get-Process -Id $editor -ErrorAction SilentlyContinue ); $i++ ) { Start-Sleep -Seconds 2 }
	if ( Get-Process -Id $editor -ErrorAction SilentlyContinue ) { "  the editor this command opened (process $editor) is still open: close it by hand." | Out-Host }
}

function Publish-Item( [string] $name, [string] $channel, $copy, [string] $note, [int] $visibility = -1 ) {
	$id = Get-ItemId $name $channel
	$editors = @( Get-Editors $copy.Project )
	if ( $editors.Count -gt 1 ) { throw "more than one editor is open on $( $copy.Project )." }
	$null = @( Get-SourceStamp $copy -Clean )
	$thumbnail = ( Get-LocalPage $name $channel ).Thumbnail

	$word = "$name $channel"
	$what = if ( $id ) { "upload to item $id" } else { 'make a NEW item' }
	if ( ( Read-Host "  Type '$word' to $what" ) -cne $word ) { throw 'not uploaded.' }

	# Stops here when Steam is not running and signed in. The upload replaces the title, so the old page is saved first.
	Open-Steam
	try {
		if ( $id ) {
			$live = Read-Live $id
			if ( $live.Owner -ne [SteamPage]::SignedInUser() ) { throw 'the signed-in Steam account does not own this item.' }
			"  old page saved in $( ( Save-Backup $name $channel $id $live ).Folder )"
		}
	}
	finally { [SteamPage]::Close() }

	$script = Join-Path $WorkshopRoot "Exports\Workshop\publish-$name-$channel.cs"
	$null = New-Item -ItemType Directory -Force ( Split-Path -Parent $script )
	Set-Content -LiteralPath $script -Value ( Get-PublishCode $copy.Project $id $note $thumbnail $visibility ) -Encoding UTF8
	$opened = 0
	try {
		$editor = if ( $editors.Count ) { $editors[0].ProcessId } else { $opened = Open-CopyEditor $copy.Project; $opened }
		& ( Get-Cli ) --connect $editor --request-timeout 3600 --call run_csharp ( ( @{ path = $script.Replace( '\', '/' ) } | ConvertTo-Json -Compress ) -replace '"', '\"' )
		if ( $LASTEXITCODE ) { throw 'the publisher failed; see the message above.' }
		@( "item $( Get-ProjectItem $copy.Project )" ) + @( Get-SourceStamp $copy -Clean ) | Set-Content -LiteralPath ( Join-Path $WorkshopRoot "Exports\Workshop\uploaded-$name-$channel.txt" ) -Encoding UTF8
	}
	finally {
		# Only the editor this command opened is closed.
		if ( $opened ) { Close-CopyEditor $opened }
		# A new item's number is in the copy as soon as Steam has the files, also when a later step failed.
		$made = Get-ProjectItem $copy.Project
		if ( $made -and -not $id ) {
			Save-ItemId $name $channel $made
			"  NEW ITEM $made saved in workshop/ids.json. Record it in tools/ReleaseRules.ps1 and commit both before the next build."
		}
	}
}

function Invoke-Update( [string[]] $names, [string] $channel, [switch] $Apply, [switch] $New, [string] $Note,
	[string[]] $Parts = @( 'description', 'thumbnail', 'gallery' ), [int] $visibility = -1 ) {
	if ( $Apply -and -not $Note ) { throw '-Apply needs -Note: the change note of this upload.' }
	Build-Copies $names $channel
	foreach ( $name in $names ) {
		$copy = Get-Copy $name $channel
		$id = Get-ItemId $name $channel
		"== $name $channel$( if ( $id ) { " (item $id)" } else { ' (NEW item)' } )"
		$problems = @( Get-CopyProblems $name $channel $copy ) + @( Get-Problems ( Get-LocalPage $name $channel ) )
		foreach ( $problem in $problems ) { "  PROBLEM: $problem" }
		# A copy that is not built yet is normal before -Apply, which builds it.
		if ( @( $problems | Where-Object { $_ -notlike 'no copy at *' } ).Count ) { $script:flagged = $true }
		if ( Test-Path -LiteralPath $copy.Folder ) {
			$files = @( Get-ChildItem -LiteralPath $copy.Folder -Recurse -File )
			"  copy: $( $copy.Folder ), $( $files.Count ) files, $( [math]::Round( ( $files | Measure-Object Length -Sum ).Sum / 1MB, 1 ) ) MiB"
		}
		if ( -not $Apply ) { '  Nothing was uploaded.'; continue }
		if ( $problems.Count ) { throw "Stopped at $name $channel`: fix the problems above." }
		if ( -not $id -and -not $New ) { throw "Stopped at $name $channel`: it has no item yet; -New makes one." }
		Publish-Item $name $channel $copy $Note $visibility

		# Then the description and pictures, on the Workshop item itself.
		$id = Get-ItemId $name $channel
		$local = Get-LocalPage $name $channel
		Open-Steam
		try {
			$live = Read-Live $id
			$diff = Compare-Page $local $live
			Show-Change $local $live $diff $Parts
			Write-Page $name $channel $id $local $live $diff $Parts -1
		}
		finally { [SteamPage]::Close() }
	}
}
