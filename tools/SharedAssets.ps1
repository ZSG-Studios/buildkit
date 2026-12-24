# One editor at a time on the linked addon folders, and joining players that really got our files.
#
# A compiled .vmat_c or .lang_c stores the ident of the project that built it. Play, the Extender and DarkRP Next link
# the same addon folders, so two of their editors open together each see the other's build as outdated and rebuild it
# without end. A player joining meanwhile asks for a file that has just changed, and goes without it: no texts, no
# materials (Docs/Team/Fixes.md item 63).
#
# Needs Harness.ps1 loaded first. Reads other editors' command lines and links only; never touches them.

# Both editors can host at once. Play keeps the engine's port; the Extender gets its own, so nobody joins the wrong one.
$script:PlayPort = 55333
$script:ExtenderPort = 55334

$script:SharedAddons = 'access', 'align', 'blueprint', 'circuit', 'safeguard', 'sign', 'stack', 'surface'
$script:SharedRoots = @( $script:SharedAddons | ForEach-Object { Join-Path $script:BuildkitRoot "$_\Assets" } ) +
	( Join-Path ( Split-Path -Parent $script:BuildkitRoot ) 'circuit_turret\Assets' )

# The addon folders a project links, as full paths.
function Get-SharedLinks( [string] $Project ) {
	$assets = Join-Path ( Split-Path -Parent $Project ) 'Assets'
	@( Get-ChildItem -LiteralPath $assets -Directory -Recurse -Depth 1 -Attributes ReparsePoint -Force -ErrorAction SilentlyContinue | ForEach-Object {
		$target = [string]@( $_.Target )[0]
		if ( $script:SharedRoots | Where-Object { $target.StartsWith( "$_\", [StringComparison]::OrdinalIgnoreCase ) } ) { $target }
	} | Sort-Object -Unique )
}

# Throws when another open editor links a folder that $Project links too.
function Assert-OnlySharedEditor( [string] $Project ) {
	$Project = [IO.Path]::GetFullPath( $Project )
	$mine = Get-SharedLinks $Project
	if ( -not $mine ) { return }
	foreach ( $editor in Get-CimInstance Win32_Process -Filter "Name = 'sbox-dev.exe'" ) {
		$match = [regex]::Match( "$( $editor.CommandLine )", '(?i)-project\s+(?:"([^"]+)"|(\S+))' )
		if ( -not $match.Success ) { throw "Another editor is open (process $( $editor.ProcessId )) and its project cannot be told. Close it first: it may use the same addon folders." }
		$other = [IO.Path]::GetFullPath( "$( $match.Groups[1].Value )$( $match.Groups[2].Value )" )
		if ( $other -eq $Project ) { continue }
		$both = @( Get-SharedLinks $other | Where-Object { $mine -contains $_ } )
		if ( $both ) {
			throw "The editor for $( [IO.Path]::GetFileNameWithoutExtension( $other ) ) is open and uses the same addon folders ($( $both.Count ) of them). Two editors keep rebuilding each other's files, and joining players then miss texts and materials. Close that editor first."
		}
	}
}

# The project of the editor that hosts on this port, and only if it is one of ours. DarkRP Next's editor uses the
# engine's default port, which is Play's too: whichever hosts first has it, and a joining game would land there.
function Get-OurHost( [int] $Port ) {
	$owners = @( Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue | ForEach-Object OwningProcess | Sort-Object -Unique )
	if ( -not $owners ) { throw "Nobody hosts on port $Port. Start hosting in our editor first. Play uses $script:PlayPort, the Extender $script:ExtenderPort." }
	foreach ( $id in $owners ) {
		$editor = Get-CimInstance Win32_Process -Filter "ProcessId = $id"
		$project = [regex]::Match( "$( $editor.CommandLine )", '(?i)-project\s+"([^"]+)"' ).Groups[1].Value
		$ours = $project -and [IO.Path]::GetFullPath( $project ).StartsWith( "$script:BuildkitRoot\", [StringComparison]::OrdinalIgnoreCase )
		$sandbox = $project -like '*\game\addons\sandbox\sandbox.sbproj'
		if ( $editor.Name -ne 'sbox-dev.exe' -or -not ( $ours -or $sandbox ) ) { throw "Port $Port is hosted by process $id ($( if ( $project ) { $project } else { $editor.Name } )), which is not ours. No game was started. Ask its owner to stop hosting, then host again." }
	}
	return $project
}

# The addon folders a project really hosts: what it links, and its own copies (the Extender's).
function Get-HostedAddons( [string] $Project ) {
	$assets = Join-Path ( Split-Path -Parent $Project ) 'Assets'
	$copies = @( @( $script:SharedAddons ) + 'turret' + 'entity\circuit' | ForEach-Object { Join-Path $assets $_ } |
		Where-Object { ( Test-Path -LiteralPath $_ ) -and -not ( Get-Item -LiteralPath $_ -Force ).LinkType } )
	@( Get-SharedLinks $Project ) + $copies
}

# Before anyone joins: one editor on the folders, every source compiled, and nothing being compiled right now.
function Wait-SharedAssets( [string] $Project, [int] $TimeoutSeconds = 60 ) {
	Assert-OnlySharedEditor $Project
	$roots = @( Get-HostedAddons $Project )
	if ( -not $roots ) { return }
	$absent = @( $script:SharedAddons | Where-Object { $addon = $_; -not ( $roots | Where-Object { ( Split-Path -Leaf $_ ) -eq $addon -and ( Get-ChildItem -LiteralPath $_ -Recurse -File -Filter *.lang_c -ErrorAction SilentlyContinue ) } ) } )
	if ( $absent ) { throw "$( [IO.Path]::GetFileNameWithoutExtension( $Project ) ) lacks these addons or their texts, so nobody may join it: $( $absent -join ', ' )" }
	$deadline = ( Get-Date ).AddSeconds( $TimeoutSeconds )
	while ( $true ) {
		$files = @{}
		foreach ( $root in $roots ) {
			foreach ( $file in Get-ChildItem -LiteralPath $root -Recurse -File -ErrorAction SilentlyContinue ) { $files[$file.FullName] = $file.LastWriteTimeUtc }
		}
		$missing = @( $files.Keys | Where-Object { $_ -match '\.(lang|vmat|vmdl|prefab|sent|sound|ag|anim)$' -and -not $files.ContainsKey( "${_}_c" ) } )
		$fresh = @( $files.Keys | Where-Object { $_.EndsWith( '_c' ) -and $files[$_] -gt [DateTime]::UtcNow.AddSeconds( -5 ) } )
		if ( -not $missing -and -not $fresh ) { return }
		if ( ( Get-Date ) -gt $deadline ) {
			throw "Our compiled files are not ready for a joining player. Missing: $( $missing.Count ), just rewritten: $( $fresh.Count ). For example $( @( $missing + $fresh )[0] )"
		}
		Start-Sleep -Seconds 2
	}
}

# After a game joined: throws when it could not download one of our files. Its log is the one begun as it started.
function Assert-GuestDownloads( [int] $GameId ) {
	$started = ( Get-Process -Id $GameId ).StartTime
	$engine = Split-Path -Parent ( Split-Path -Parent ( Split-Path -Parent ( Get-SboxCli ) ) )
	$text = $null
	$nearest = 20
	foreach ( $log in Get-ChildItem ( Join-Path $engine 'logs\sbox*.log' ) | Where-Object { $_.Name -match '^sbox(-\d.*)?\.log$' -and $_.LastWriteTime -ge $started } ) {
		$reader = New-Object IO.StreamReader ( [IO.File]::Open( $log.FullName, 'Open', 'Read', 'ReadWrite, Delete' ) )
		try { $content = $reader.ReadToEnd() } finally { $reader.Dispose() }
		$stamp = [regex]::Match( $content, '^\D*(\d{4}/\d\d/\d\d \d\d:\d\d:\d\d)' ).Groups[1].Value
		if ( -not $stamp ) { continue }
		$apart = [math]::Abs( ( [DateTime]::ParseExact( $stamp, 'yyyy/MM/dd HH:mm:ss', [Globalization.CultureInfo]::InvariantCulture ) - $started ).TotalSeconds )
		if ( $apart -lt $nearest ) { $nearest = $apart; $text = $content }
	}
	if ( $null -eq $text ) { throw "The log of the joined game ($GameId) was not found, so its downloads cannot be checked." }
	$failed = @( [regex]::Matches( $text, 'Failed to download (?:file|asset) (\S+?)[!.]?\s' ) | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique )
	$ours = @( $failed | Where-Object { $_ -match "^/?(entity/)?($( $script:SharedAddons -join '|' )|turret)/" } )
	if ( $ours ) { throw "The joined game is missing $( $ours.Count ) of our files, so nothing seen in it counts: $( ( $ours | Select-Object -First 5 ) -join ', ' )" }
	Write-Host "Joined game: 0 of our files failed to download$( if ( $failed ) { " ($( $failed.Count ) of others did)" } )."
}

# Runs C# in the joined game until its answer matches. It cannot be reached while it starts or loads.
function Wait-GuestAnswer( [int] $GameId, [string] $Code, [string] $Expect, [int] $TimeoutSeconds = 120 ) {
	$file = Join-Path ( [IO.Path]::GetTempPath() ) "buildkit-guest-$GameId.cs"
	[IO.File]::WriteAllText( $file, $Code )
	$previous = $script:HarnessEditorId
	$script:HarnessEditorId = $GameId
	$deadline = ( Get-Date ).AddSeconds( $TimeoutSeconds )
	$answer = ''
	try {
		while ( ( Get-Date ) -lt $deadline ) {
			if ( -not ( Get-Process -Id $GameId -ErrorAction SilentlyContinue ) ) { throw 'The joined game exited.' }
			$answer = try { Invoke-HarnessTool 'run_csharp' @{ path = $file.Replace( '\', '/' ) } | Out-String } catch { "$_" }
			if ( $answer -match $Expect ) { return }
			Start-Sleep -Seconds 2
		}
		throw "The joined game did not get to '$Expect' in $TimeoutSeconds seconds. Last answer: $( $answer.Trim() )"
	}
	finally { $script:HarnessEditorId = $previous; Remove-Item -LiteralPath $file -ErrorAction SilentlyContinue }
}

# Play is an addon project: its host never sends the files, a player needs the package "local.buildkit_play". Without
# this a joined game runs our scripts with no texts, styles, sounds or models, and no failed download says so. The
# Extender is a game project and sends its files itself.
function Add-PlayToGuest( [int] $GameId, [int] $TimeoutSeconds = 120 ) {
	$project = Join-Path $script:BuildkitRoot 'play\play.sbproj'
	Wait-GuestAnswer $GameId 'return Sandbox.Networking.IsClient && !Sandbox.Networking.IsConnecting && Sandbox.FileSystem.Mounted.FindFile( "/", "*.csx", true ).Any() ? "guest-ready" : "waiting";' 'guest-ready' $TimeoutSeconds
	Wait-GuestAnswer $GameId @"
var type = AppDomain.CurrentDomain.GetAssemblies().Select( a => a.GetType( "Sandbox.Project" ) ).First( t => t is not null );
var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
type.GetMethod( "AddFromFile", flags ).Invoke( null, new object[] { @"$project", true } );
// Registering mounts the files for managed code only. Models and materials are read by the native engine.
var native = AppDomain.CurrentDomain.GetAssemblies().Select( a => a.GetType( "NativeEngine.FullFileSystem" ) ).First( t => t is not null );
native.GetMethod( "AddProjectPath", flags ).Invoke( null, new object[] { "local.buildkit_play", @"$( Join-Path ( Split-Path -Parent $project ) 'Assets' )" } );
Sandbox.Networking.Disconnect();
return "guest-registered";
"@ 'guest-registered' $TimeoutSeconds
	Start-Sleep -Seconds 5
	Wait-GuestAnswer $GameId 'Sandbox.Networking.Connect( "local" ); return "guest-reconnecting";' 'guest-reconnecting' $TimeoutSeconds
	Start-Sleep -Seconds 5
}

# The joined game holds every addon's text file. Files that were never offered fail here, not only failed downloads.
function Assert-GuestAddons( [int] $GameId, [int] $TimeoutSeconds = 60 ) {
	$files = ( $script:SharedAddons | ForEach-Object { "`"$_/$_.lang_c`"" } ) -join ', '
	Wait-GuestAnswer $GameId "var lacking = new[] { $files }.Where( x => !Sandbox.FileSystem.Mounted.FileExists( x ) ).ToArray(); return !Sandbox.Networking.IsClient || Sandbox.Networking.IsConnecting ? `"not joined`" : lacking.Length == 0 ? `"guest-has-addons`" : `"lacks `" + string.Join( `" `", lacking );" 'guest-has-addons' $TimeoutSeconds
}
