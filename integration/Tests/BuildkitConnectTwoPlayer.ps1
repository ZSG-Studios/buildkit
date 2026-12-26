# Item 103 with two players: BuildkitConnectTwoPlayer.ps1 -EditorPid <pid of the Buildkit editor>
# Run it holding the editor's lock, with that editor in Play and hosting privately. It builds the stage,
# joins one guest late, moves the players, compares what both games show and saves both screens to
# Exports/TwoPlayerConnect. It stops only the guest it started. Look at every picture afterwards.
param( [Parameter( Mandatory )][int] $EditorPid )
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent ( Split-Path -Parent $PSScriptRoot )
. "$root\tools\Engine.ps1"
$env:FACEPUNCH_ENGINE = Get-MasterEngine
. "$root\tools\Harness.ps1"
. "$root\tools\Workshop\Pictures.ps1"
$out = "$root\Exports\TwoPlayerConnect"
New-Item -ItemType Directory -Force $out | Out-Null
Get-ChildItem $out -Filter *.png | Remove-Item
$script:PictureFolder = $out
$script:Lines = [Collections.Generic.List[string]]::new()

function Say( [string] $Text ) { $line = "$( Get-Date -Format HH:mm:ss ) $Text"; Write-Host $line; $script:Lines.Add( $line ) }
# Addon types are only visible inside Game.Scripting.Run.
function Invoke-Addon( [int] $On, [string] $Body ) {
	$script:HarnessEditorId = $On
	$file = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-connect-' + [guid]::NewGuid().ToString('N') + '.cs' )
	[IO.File]::WriteAllText( $file, 'return Game.Scripting.Run<string>( @"' + "`n" + $Body.Replace( '"', '""' ) + "`n" + '" );', [Text.UTF8Encoding]::new( $false ) )
	try { return ( Invoke-HarnessTool 'run_csharp' @{ path = $file.Replace('\','/') } | Out-String ).Trim().Trim( '"' ) }
	finally { Remove-Item -LiteralPath $file -ErrorAction SilentlyContinue }
}
# Seconds since any gun last fired; nobody but the turret shoots here. Its rounds can't tell: the engine takes none from a gun nobody holds.
function Get-LastShot {
	$script:HarnessEditorId = $EditorPid
	$file = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-shot-' + [guid]::NewGuid().ToString('N') + '.cs' )
	[IO.File]::WriteAllText( $file, @'
var guns = Game.ActiveScene.GetAllComponents<BaseCombatWeapon>().ToList();
if ( guns.Count == 0 ) throw new Exception( "no gun in the game" );
var since = typeof( BaseCombatWeapon ).GetProperty( "TimeSinceShoot", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic );
return guns.Min( x => ((TimeSince)since.GetValue( x )).Relative ).ToString( "0.00", System.Globalization.CultureInfo.InvariantCulture );
'@, [Text.UTF8Encoding]::new( $false ) )
	try { return [double]::Parse( ( Invoke-HarnessTool 'run_csharp' @{ path = $file.Replace('\','/') } | Out-String ).Trim().Trim( '"' ), [Globalization.CultureInfo]::InvariantCulture ) }
	finally { Remove-Item -LiteralPath $file -ErrorAction SilentlyContinue }
}
# Pictures may show no account name, so both games show neutral ones. Again after every join.
function Hide-Names {
	foreach ( $on in @( $EditorPid; if ( $guest ) { $guest } ) ) { $script:HarnessEditorId = $on; Invoke-PictureScript 'names.cs' @{ COMMAND = 'hide' } | Out-Null }
	$script:HarnessEditorId = $EditorPid
}
function Judge( [string] $Name, [string] $Wrong ) { Say $( if ( $Wrong ) { "FAIL | $Name | $Wrong" } else { "PASS | $Name" } ) }
function Picture( [int] $On, [string] $Name ) {
	$script:HarnessEditorId = $On
	try { Save-Picture $Name } catch { Say "FAIL | picture $Name | $_" }
}
# From beside the turret, with it large in front and the host it may aim at behind it. Its own camera: a player who
# steps this close hides the target.
function Turret-Picture( [int] $On, [string] $Name ) {
	$script:HarnessEditorId = $On
	try {
		$wrong = Invoke-Addon $On @'
var scene = Game.ActiveScene;
var turret = scene.GetAllComponents<KestrelTurret>().Single();
var target = scene.GetAllComponents<Player>().First( x => x.Network.Owner is { IsHost: true } );
foreach ( var old in scene.Children.Where( x => x.Name == "workshop_camera" ).ToArray() ) old.DestroyImmediate();
var from = turret.WorldPosition + Vector3.Up * 14;
var away = (target.WorldPosition - turret.WorldPosition).WithZ( 0 ).Normal;
var side = Vector3.Cross( Vector3.Up, away );
var go = new GameObject( true, "workshop_camera" );
go.NetworkMode = NetworkMode.Never;
go.WorldPosition = from - away * 45 + side * 45 + Vector3.Up * 24;
go.WorldRotation = Rotation.LookAt( from + away * 60 + Vector3.Up * 8 - go.WorldPosition );
var camera = go.AddComponent<CameraComponent>();
camera.IsMainCamera = false;
camera.FieldOfView = 80;
camera.ZNear = 1;
camera.ZFar = 20000;
return "";
'@
		if ( $wrong ) { throw $wrong }
		Start-Sleep -Milliseconds 300
		Save-Picture $Name -Free
	}
	catch { Say "FAIL | picture $Name | $_" }
	finally { Invoke-Addon $On 'foreach ( var old in Game.ActiveScene.Children.Where( x => x.Name == "workshop_camera" ).ToArray() ) old.DestroyImmediate(); return "";' | Out-Null }
}
function Compare-Screens( [string] $Name, [int] $Guest ) {
	$a = Invoke-Addon $EditorPid 'return BuildkitConnectScreens.Read();'
	$b = Invoke-Addon $Guest 'return BuildkitConnectScreens.Read();'
	Judge "$Name`: both games show the same" $( if ( $a -ne $b -or -not $a ) { "host: $a  ||  guest: $b" } )
}
function Walk( [int] $On, [float] $Ahead, [float] $Side, [float] $LookSide = 0 ) {
	$to = ( Invoke-Addon $EditorPid "return BuildkitConnectStage.Point( ${Ahead}f, ${Side}f );" ) -split ' '
	$look = ( Invoke-Addon $EditorPid "return BuildkitConnectStage.Point( 300f, ${LookSide}f );" ) -split ' '
	$answer = Invoke-Addon $On "return BuildkitConnectScreens.Walk( $( $to[0] )f, $( $to[1] )f, $( $to[2] )f, $( $look[0] )f, $( $look[1] )f, $( [float]$look[2] + 40 )f );"
	if ( $answer ) { Say "FAIL | move | $answer" }
}

$guest = 0
try {
	Hide-Names
	Judge 'the stage was built' ( Invoke-Addon $EditorPid 'return BuildkitConnectStage.Build();' )
	$hostName = Invoke-Addon $EditorPid 'return Connection.Local.DisplayName;'
	Walk $EditorPid 0 0
	Start-Sleep 2
	# Held for a second only: the thruster keeps pushing, and a longer press sends the crate out of the map.
	Invoke-Addon $EditorPid 'return BuildkitConnectStage.Press( true );' | Out-Null
	Start-Sleep 1
	Judge 'host alone: finder into lamp, screens, Sign and radio; door shut away from it; one button lifts the crate' `
		( Invoke-Addon $EditorPid "return BuildkitConnectStage.Expect( `"$hostName`", false, true );" )
	Invoke-Addon $EditorPid 'return BuildkitConnectStage.Press( false );' | Out-Null
	Picture $EditorPid 'connect-host-alone'

	$script:HarnessEditorId = $EditorPid
	$guest = [int]( & "$root\tools\Join-Guest.ps1" -Window | Select-Object -Last 1 )
	Say "late guest $guest"
	Start-Sleep 5
	Hide-Names
	Walk $guest 0 -120
	Start-Sleep 3
	Compare-Screens 'late joiner' $guest
	Picture $guest 'connect-guest-late'

	# A new camera with its default settings, the finder wired straight in: it stays put and looks at the host.
	Walk $EditorPid 60 -640 -690
	Walk $guest -60 -730 -690
	Start-Sleep 3
	$spot = ( Invoke-Addon $EditorPid 'return BuildkitConnectStage.Point( 260f, -620f );' ) -split ' '
	foreach ( $one in @( 'host', $EditorPid ), @( 'late guest', $guest ) ) {
		Judge "default camera, $( $one[0] )'s game: it looks at the host" ( Invoke-Addon $one[1] "return BuildkitConnectScreens.LooksAtHost( $( $spot[0] )f, $( $spot[1] )f );" )
	}
	Picture $EditorPid 'connect-host-default-camera'
	Picture $guest 'connect-guest-default-camera'
	Walk $guest 0 -120

	Walk $EditorPid 260 360
	Walk $guest 0 -120
	Start-Sleep 3
	Judge 'owner at the door: it opens; the button was let go: the crate is down again' `
		( Invoke-Addon $EditorPid "return BuildkitConnectStage.Expect( `"$hostName`", true, false );" )
	Compare-Screens 'door open' $guest
	Picture $EditorPid 'connect-host-door'
	Picture $guest 'connect-guest-door'

	Walk $EditorPid -700 0
	Walk $guest 260 360
	Start-Sleep 3
	Judge 'guest at the owner-only door: it stays shut, and the finder names the guest' `
		( Invoke-Addon $EditorPid "return BuildkitConnectStage.Expect( `"$( Invoke-Addon $guest 'return Connection.Local.DisplayName;' )`", false, false );" )
	Compare-Screens 'guest at the door' $guest
	Picture $guest 'connect-guest-at-door'

	# The guest's turret: one press mounts the gun, the wired Player Filter arms it (easy wiring) and picks who it aims
	# at. The host is the target: a filter lets real accounts through only, and this guest's number is made up.
	Judge 'the turret was placed' ( Invoke-Addon $EditorPid 'return BuildkitConnectStage.Turret();' )
	Walk $guest 230 700
	Walk $EditorPid 160 760
	Start-Sleep 1
	Judge "the guest takes out the gun" ( Invoke-Addon $guest 'var p = Player.FindForConnection( Connection.Local ); var gun = p.GetComponentInChildren<Colt1911Weapon>( true ); if ( !gun.IsValid() ) return "the guest has no Colt"; p.GetComponent<PlayerInventory>().SwitchWeapon( gun ); return "";' )
	$face = 'var p = Player.FindForConnection( Connection.Local ); var t = Game.ActiveScene.GetAllComponents<KestrelTurret>().Single(); var eye = p.EyeTransform; var hit = Game.ActiveScene.Trace.Ray( eye.Position, eye.Position + eye.Rotation.Forward * 128f ).IgnoreGameObjectHierarchy( p.GameObject ).Run(); var seen = hit.Hit && hit.GameObject.IsValid() && hit.GameObject.Root == t.GameObject; p.GetComponent<PlayerController>().EyeAngles = Rotation.LookAt( (t.WorldPosition + Vector3.Up * 12 - eye.Position).Normal ).Angles(); return seen ? "" : $"the guest at {p.WorldPosition} does not look at the turret at {t.WorldPosition}";'
	foreach ( $look in 1..5 ) { Start-Sleep -Milliseconds 400; $seen = Invoke-Addon $guest $face; if ( -not $seen ) { break } }
	Judge 'the guest looks at the turret' $seen
	Start-Sleep 1
	Invoke-Addon $guest 'Game.ActiveScene.GetAllComponents<KestrelTurret>().Single().Operate( false, false ); return "";' | Out-Null
	Start-Sleep 1
	Judge "one press mounts the guest's gun" ( Invoke-Addon $EditorPid 'return Game.ActiveScene.GetAllComponents<KestrelTurret>().Single().Gun.IsValid() ? "" : "no gun on the turret";' )
	Walk $guest 120 660
	# Both look at it: the host down the barrel, the guest from the side.
	foreach ( $game in $EditorPid, $guest ) { Invoke-Addon $game 'var p = Player.FindForConnection( Connection.Local ); var t = Game.ActiveScene.GetAllComponents<KestrelTurret>().Single(); p.GetComponent<PlayerController>().EyeAngles = Rotation.LookAt( (t.WorldPosition + Vector3.Up * 20 - p.EyeTransform.Position).Normal ).Angles(); return "";' | Out-Null }
	$aim = 'var t = Game.ActiveScene.GetAllComponents<KestrelTurret>().Single(); var e = t.TargetEntity; var p = e.IsValid() ? e.Root.GetComponent<Player>() : null; return $"armed={t.Armed} target={(p.IsValid() ? (p.IsLocalPlayer ? "host" : "owner") : "none")} why={t.Status}";'
	foreach ( $case in @( 'listed', 'host', 'aims at the host, never at its owner' ), @( 'blocked', 'none', 'aims at nobody' ), @( 'owner', 'none', 'aims at nobody, not even its owner' ) ) {
		Judge "turret: the filter takes '$( $case[0] )'" ( Invoke-Addon $EditorPid "return BuildkitConnectStage.Allow( `"$( $case[0] )`" );" )
		Start-Sleep 4
		$got = Invoke-Addon $EditorPid $aim
		Judge "turret, host $( $case[0] ): it $( $case[2] ) ($got)" $( if ( $got -notlike "armed=True target=$( $case[1] ) *" ) { $got } )
		Turret-Picture $EditorPid "connect-host-turret-$( $case[0] )"
		Turret-Picture $guest "connect-guest-turret-$( $case[0] )"
	}

	# The same three with Fire wired and on. Listed comes last again: it shows the gun could still fire at the other two.
	$health = 'var t = Game.ActiveScene.GetAllComponents<KestrelTurret>().Single(); var host = Player.FindLocalPlayer(); var owner = Game.ActiveScene.GetAllComponents<Player>().First( x => x != host ); return $"{host.Health:0} {owner.Health:0} {t.Status}";'
	foreach ( $case in 'listed', 'blocked', 'owner', 'listed' ) {
		$wrong = Invoke-Addon $EditorPid "return BuildkitConnectStage.Allow( `"$case`" );"
		Start-Sleep 3
		$idle = ( Invoke-Addon $EditorPid $health ) -split ' ', 3
		$on = [Diagnostics.Stopwatch]::StartNew()
		$wrong += Invoke-Addon $EditorPid 'return BuildkitConnectStage.Fire( true );'
		# Time enough to aim and shoot; it stops at the first hit.
		for ( $i = 0; $i -lt 8; $i++ ) { Start-Sleep -Milliseconds 300; $now = ( Invoke-Addon $EditorPid $health ) -split ' ', 3; if ( [int]$now[0] -lt 1000 ) { break } }
		$since = Get-LastShot
		$fired = $since -lt $on.Elapsed.TotalSeconds
		$wrong += Invoke-Addon $EditorPid 'return BuildkitConnectStage.Fire( false );'
		$hit = 1000 - [int]$now[0]
		$said = "$( if ( $fired ) { 'it fired' } else { 'no shot' } ), last shot $since s ago, Fire on for $( $on.Elapsed.TotalSeconds.ToString( '0.0' ) ) s, host lost $hit, owner lost $( [int]$idle[1] - [int]$now[1] ), '$( $now[2] )'"
		if ( [int]$now[1] -lt [int]$idle[1] ) { $wrong += 'the owner was hit; ' }
		if ( $case -eq 'listed' -and ( -not $fired -or $hit -le 0 ) ) { $wrong += 'the listed player was not shot; ' }
		if ( $case -ne 'listed' -and ( $fired -or $hit -ne 0 ) ) { $wrong += 'it fired; ' }
		Judge "turret firing, host $case ($said)" $wrong
	}
	Invoke-Addon $EditorPid 'Player.FindLocalPlayer().Health = 100; return "";' | Out-Null

	# A listed player leaves, stays in the owner's list by name, comes back and is let through.
	Walk $EditorPid -700 0
	$id = Invoke-Addon $guest 'return Connection.Local.SteamId.ToString();'
	$name = Invoke-Addon $guest 'return Connection.Local.DisplayName;'
	# The list takes real accounts only, and a second game on one PC has a made-up number.
	if ( [long]$id -gt 76561202255233023 ) { Say "NOT TESTED | the listed player who leaves and comes back: needs a second real Steam account, $id is not one"; if ( $script:Lines -match 'FAIL \|' ) { exit 1 }; return }
	Judge "the guest is put on the door filter's list" ( Invoke-Addon $EditorPid "return BuildkitConnectStage.List( `"$id`" );" )
	Start-Sleep 2
	Stop-Process -Id $guest
	$guest = 0
	$shown = '(here)'
	for ( $i = 0; $i -lt 90 -and $shown -eq '(here)'; $i++ ) { Start-Sleep 1; $shown = Invoke-Addon $EditorPid "return BuildkitConnectStage.Listed( `"$id`" );" }
	Judge "the guest has left and the owner's list still shows their name ($shown)" $( if ( $shown -ne $name ) { "wanted $name" } )

	$script:HarnessEditorId = $EditorPid
	$guest = [int]( & "$root\tools\Join-Guest.ps1" -Window | Select-Object -Last 1 )
	Say "rejoined guest $guest"
	Start-Sleep 5
	Hide-Names
	$again = Invoke-Addon $guest 'return Connection.Local.SteamId.ToString();'
	Judge 'the same player is back' $( if ( $again -ne $id ) { "was $id, is $again" } )
	Walk $guest 260 360
	Start-Sleep 3
	$door = Invoke-Addon $EditorPid 'return BuildkitConnectStage.DoorOpen();'
	Judge 'the listed guest gets through: the door opens' $( if ( $door -ne 'open' ) { $door } )
	Picture $EditorPid 'connect-host-rejoined'
	Picture $guest 'connect-guest-rejoined'
}
finally {
	$script:HarnessEditorId = $EditorPid
	try { Invoke-Addon $EditorPid 'return BuildkitConnectStage.Clear();' | Out-Null } catch { Say "FAIL | clear | $_" }
	if ( $guest ) { Stop-Process -Id $guest -ErrorAction SilentlyContinue }
	[IO.File]::WriteAllLines( "$out\results.txt", $script:Lines )
}
if ( $script:Lines -match 'FAIL \|' ) { exit 1 }
