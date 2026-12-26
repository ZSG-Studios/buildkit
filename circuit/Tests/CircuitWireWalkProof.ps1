<#
.SYNOPSIS
Proves four Circuit fixes live, for one player: the Wire panel stays put while walking round a part, it moves on
to the next part after a connect, sphere and line sensors trigger a Speaker every time someone returns, and the Wire
tool picks the device in front of another.

.DESCRIPTION
Panels open with middle mouse here; the auto set runs the connects with "Open ports by aiming" on.
Needs the Buildkit Play editor open on Steam's s&box, in edit mode, with no unsaved changes. It takes that editor's
lock, starts Play at 1920x1080, walks and clicks with engine input, and puts Play, view, open scene and tool settings
back. It starts no editor. Keep hands off mouse and keyboard of that editor while it runs.
Pictures and results.txt go to Exports/WireWalk. Look at every picture afterwards.

.PARAMETER Only
Run only these: small, large, connect, auto, sensors, stacked.
#>
param( [string[]] $Only )
$ErrorActionPreference = 'Stop'
# Run with -File, a list arrives as one string.
if ( $Only ) { $Only = @( $Only -split ',' ) }
$root = Split-Path -Parent ( Split-Path -Parent $PSScriptRoot )
. "$root\tools\Workshop\Pictures.ps1"
$script:PictureFolder = Join-Path $root 'Exports\WireWalk'
$script:Lines = [Collections.Generic.List[string]]::new()

function Say( [string] $Text ) { Write-Host $Text; $script:Lines.Add( $Text ) }
function Show-Report( [string] $Name, $Report ) {
	foreach ( $note in $Report.notes ) { Say "NOTE | $Name | $note" }
	foreach ( $ok in $Report.passed ) { Say "PASS | $Name | $ok" }
	foreach ( $wrong in $Report.failed ) { Say "FAIL | $Name | $wrong"; $script:Failed.Add( "$Name`: $wrong" ) }
}

# Game code: the workshop helpers (Part, Wire, Own, Look, Done) in front of the body.
function Invoke-Stage( [string] $Body ) {
	$code = [IO.File]::ReadAllText( "$root\tools\Workshop\common.cs" ) + "`n" + $Body
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-walk-' + [guid]::NewGuid() + '.txt' )
	[IO.File]::WriteAllText( $path, $code, [Text.UTF8Encoding]::new( $false ) )
	try { $text = "$( ( Invoke-PictureScript 'game.cs' @{ CODE = $path } ).text )" }
	finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
	if ( $text -like 'FAILED*' ) { throw $text }
}

# Editor code, outside the script sandbox: it sends input, asks the Wire tool what it is on through its public
# properties, and reads the port cards from the panel drawn in the scene (CircuitPortMarkers draws them).
$live = @'
var passed = new List<string>();
var failed = new List<string>();
var notes = new List<string>();
object Report() => new { passed, failed, notes };
void Check( bool ok, string what ) { (ok ? passed : failed).Add( what ); }
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
object Get( object from, string name )
{
	for ( var type = from.GetType(); type is not null; type = type.BaseType )
	{
		var field = type.GetField( name, flags );
		if ( field is not null ) return field.GetValue( from );
		var property = type.GetProperty( name, flags );
		if ( property is not null ) return property.GetValue( from );
	}
	throw new Exception( "No member " + name + " on " + from.GetType().Name );
}
var body = Game.Scripting.Run<GameObject>( "return Player.FindLocalPlayer().GameObject;" );
var controller = body.GetComponent<PlayerController>();
var camera = Game.ActiveScene.Camera;
Component Tool() => Game.ActiveScene.GetAllComponents<Component>().FirstOrDefault( x => x.Active && x.GetType().Name == "CircuitWireTool" );
var tool = Tool();
if ( tool is null ) { failed.Add( "the Wire tool is not out" ); return Report(); }
Sandbox.WorldPanel Panel() => Game.ActiveScene.GetAllComponents<Sandbox.WorldPanel>().FirstOrDefault( x => x.Active && x.GameObject.Name == "circuit_port_cards" );
// The cards' plane: middle, the way they are read, size, and rows of 40 layout units, two panel pixels each.
Vector3 Centre() => Panel().WorldPosition;
Rotation Facing() => Rotation.LookAt( -Panel().WorldRotation.Forward, Panel().WorldRotation.Up );
float Unit() => Panel().WorldScale.x / 10f;
int Rows() => Panel() is { } shown ? (int)MathF.Round( shown.PanelSize.y / 80f ) : 0;
IEnumerable<Sandbox.UI.Panel> Under( Sandbox.UI.Panel root ) => root.Children.SelectMany( x => Under( x ).Prepend( x ) );
// Where each port's card is in the world, by the name written on it.
Dictionary<string, Vector3> Cards()
{
	var found = new Dictionary<string, Vector3>();
	if ( Panel() is not { } shown ) return found;
	var all = Under( shown.GetPanel() ).ToList();
	var root = all.FirstOrDefault( x => x.HasClass( "wire-float" ) );
	if ( root is null || root.Box.Rect.Width <= 0 ) return found;
	var whole = root.Box.Rect;
	foreach ( var card in all.Where( x => x.HasClass( "wire-card" ) ) )
	{
		var name = Under( card ).OfType<Sandbox.UI.Label>().FirstOrDefault( x => x.HasClass( "wire-port-id" ) );
		if ( name is null ) continue;
		var across = (card.Box.Rect.Center.x - whole.Left) / whole.Width - 0.5f;
		var down = (card.Box.Rect.Center.y - whole.Top) / whole.Height - 0.5f;
		found[name.Text] = Centre() + Facing().Right * (across * shown.PanelSize.x * 0.5f * Unit()) - Facing().Up * (down * shown.PanelSize.y * 0.5f * Unit());
	}
	return found;
}
GameObject Device( string label ) => Game.Scripting.Run<GameObject>( "return Game.ActiveScene.GetAllComponents<CircuitComponent>().FirstOrDefault( x => x.WireLabel == \"" + label + "\" )?.GameObject;" );
GameObject Aimed() => (Get( tool, "Aimed" ) as Component)?.GameObject;
bool On( GameObject part ) => Aimed() == part && Rows() > 0;
void AimAt( Vector3 point ) => controller.EyeAngles = Rotation.LookAt( point - camera.WorldPosition ).Angles();
bool Connecting() => (bool)Get( tool, "Connecting" );
GameObject Looked() => (Get( tool, "Looked" ) as Component)?.GameObject;
// Whether panels open by aiming. The session puts the player's own choice back afterwards.
var auto = false;
void OpenByAiming( bool on )
{
	auto = on;
	tool.GetType().GetProperty( "AutoOpen" ).SetValue( tool, on );
}
// Aims at the part and, where aiming alone opens nothing, presses middle mouse on it once.
async Task<bool> Focus( GameObject part, double seconds, Vector3? offset = null )
{
	Vector3 Spot() => part.GetBounds().Center + (offset ?? Vector3.Zero);
	var until = RealTime.Now + seconds;
	var presses = auto || Connecting();
	while ( !presses && Looked() != part && !On( part ) && RealTime.Now < until ) { AimAt( Spot() ); await Task.Delay( 16, cancellationToken ); }
	if ( !presses && Looked() == part && !On( part ) ) await Press( "MouseMiddle" );
	do { AimAt( Spot() ); await Task.Delay( 16, cancellationToken ); }
	while ( !On( part ) && RealTime.Now < until );
	return On( part );
}
// Resting the crosshair on a part opens nothing until a button is pressed.
async Task Quiet( GameObject part, string name, Vector3? offset = null )
{
	var opened = false;
	var seen = false;
	var until = RealTime.Now + 1.0;
	while ( RealTime.Now < until )
	{
		AimAt( part.GetBounds().Center + (offset ?? Vector3.Zero) );
		await Task.Delay( 16, cancellationToken );
		opened |= Aimed() is not null || Rows() > 0;
		seen |= Looked() == part;
	}
	Check( !opened, $"aiming at {name} for a second opened no panel" );
	if ( !seen ) notes.Add( $"the tool never named {name} as the part looked at" );
}var router = typeof( Sandbox.Input ).Assembly.GetType( "Sandbox.Engine.InputRouter" );
var statics = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
void Send( string method, params object[] values )
{
	var target = router.GetMethods( statics ).First( x => x.Name == method && x.GetParameters().Length == values.Length );
	var types = target.GetParameters();
	target.Invoke( null, values.Select( ( x, i ) => types[i].ParameterType.IsEnum
		? Enum.Parse( types[i].ParameterType, (string)x ) : Convert.ChangeType( x, types[i].ParameterType ) ).ToArray() );
}
bool Wired( string label ) => Game.Scripting.Run<bool>( "return Game.ActiveScene.GetAllComponents<CircuitComponent>().First( x => x.WireLabel == \"" + label + "\" ).IsWired( \"On\" );" );
string AimedPort() => Get( tool, "AimedPort" ) is { } port ? (string)Get( port, "Id" ) : null;
async Task<bool> OnPort( string label, string port )
{
	var part = Device( label );
	if ( !await Focus( part, 2 ) ) { failed.Add( $"the panel did not open on {label}" ); return false; }
	await Task.Delay( 700, cancellationToken );
	var until = RealTime.Now + 2;
	do
	{
		if ( Cards().TryGetValue( port, out var spot ) ) AimAt( spot );
		await Task.Delay( 100, cancellationToken );
	}
	while ( (AimedPort() != port || !On( part )) && RealTime.Now < until );
	if ( AimedPort() == port && On( part ) ) return true;
	failed.Add( $"could not aim at {label}.{port} (on {AimedPort()})" );
	return false;
}
async Task Press( string button )
{
	Send( "OnMouseButton", button, true, 1 );
	await Task.Delay( 100, cancellationToken );
	Send( "OnMouseButton", button, false, 1 );
}
Task Click() => Press( "MouseLeft" );
'@

function Invoke-Live( [string] $Body, [hashtable] $With = @{} ) {
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-walk-' + [guid]::NewGuid() + '.txt' )
	[IO.File]::WriteAllText( $path, "$live`n$Body", [Text.UTF8Encoding]::new( $false ) )
	try { return Invoke-HarnessScript $path $With }
	finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
}

# 1. One full circle round a part, the view held on it. The cards' lower edge stays in its spot (a hair of drift while
# they turn), and spot, facing and size may change no faster than the eyes move round it.
$circle = @'
var part = Device( "__LABEL__" );
if ( part is null ) { failed.Add( "no part" ); return Report(); }
var centre = part.GetBounds().Center;
var half = part.GetBounds().Size.Length * 0.5f;
var radius = __LARGE__ ? Math.Max( 45f, half / 0.45f ) : Math.Max( 120f, half / 0.2f );
body.WorldPosition = new Vector3( centre.x - radius, centre.y, 0 );
await Task.Delay( 200, cancellationToken );
OpenByAiming( false );
await Quiet( part, "__LABEL__" );
if ( !await Focus( part, 3 ) ) { failed.Add( $"the panel never opened on the part (looked at {Looked()?.Name ?? "nothing"})" ); return Report(); }
var settle = RealTime.Now + 1.5;
while ( RealTime.Now < settle ) { AimAt( centre ); await Task.Delay( 16, cancellationToken ); }

Vector3? origin = null; var drift = 0f;
var frames = 0; var lost = 0; var moved = 0; var turnedBad = 0; var sizedBad = 0;
var worstMove = 0f; var worstTurn = 0f; var worstSize = 0f;
var has = false;
// The panel is placed before the camera moves, so its turn answers the eye's steps of the two frames before this one.
float walk1 = 0, walk2 = 0; var steps = 0;
// Saving a picture stalls the frame, so turning is not judged for the few frames after one.
var stalled = 0;
Vector3 lastBase = default, lastEye = default; Rotation lastView = default; float lastUnit = 0;
var trace = new List<string> { "frame,eye_x,eye_y,eye_z,base_x,base_y,base_z,view_pitch,view_yaw,view_roll,unit,rows" };
void Record()
{
	frames++;
	if ( !On( part ) ) { lost++; has = false; return; }
	var eye = camera.WorldPosition;
	var unit = Unit();
	var view = Facing();
	var foot = Centre() - view.Up * (Rows() * 20f * unit);
	var turn = view.Angles();
	trace.Add( FormattableString.Invariant( $"{frames},{eye.x:0.##},{eye.y:0.##},{eye.z:0.##},{foot.x:0.##},{foot.y:0.##},{foot.z:0.##},{turn.pitch:0.##},{turn.yaw:0.##},{turn.roll:0.##},{unit:0.#####},{Rows()}" ) );
	origin ??= foot;
	drift = Math.Max( drift, foot.Distance( origin.Value ) );
	if ( has )
	{
		var walked = eye.Distance( lastEye );
		var away = Math.Max( (foot - eye).WithZ( 0 ).Length, 8f );
		var step = foot.Distance( lastBase );
		var angle = Vector3.GetAngle( view.Forward, lastView.Forward );
		var grew = Math.Abs( unit / lastUnit - 1f );
		worstMove = Math.Max( worstMove, step ); worstTurn = Math.Max( worstTurn, angle ); worstSize = Math.Max( worstSize, grew );
		if ( step > 0.5f + walked * 0.1f ) moved++;
		var before = MathF.Max( walk1, walk2 );
		if ( steps >= 2 && stalled == 0 && angle > MathF.Atan( before / away ) * 180f / MathF.PI * 2f + 0.5f ) turnedBad++;
		walk2 = walk1; walk1 = walked; steps++;
		if ( stalled > 0 ) stalled--;
		if ( grew > walked / away * 2f + 0.005f ) sizedBad++;
	}
	has = true; lastBase = foot; lastEye = eye; lastView = view; lastUnit = unit;
}
var token = new GameObject( true, "wire_walk" );
var walking = true;
void Hold()
{
	if ( !token.IsValid() || !walking ) return;
	var from = (body.WorldPosition - centre).WithZ( 0 );
	var out_ = from.Normal;
	var along = new Vector3( -out_.y, out_.x, 0 );
	var wish = along + out_ * Math.Clamp( (radius - from.Length) / 20f, -1f, 1f );
	Sandbox.Input.AnalogMove = Rotation.FromYaw( controller.EyeAngles.yaw ).Inverse * wish.Normal;
}
var total = 0f; var quarter = 0; var picture = 0;
void Shot()
{
	var bitmap = new Bitmap( 1920, 1080 );
	try
	{
		camera.RenderToBitmap( bitmap, true );
		System.IO.File.WriteAllBytes( @"__OUT__" + "/__NAME__-" + (++picture) + ".png", bitmap.ToPng() );
	}
	finally { bitmap.Dispose(); }
}
Shot();
float Heading() => MathF.Atan2( body.WorldPosition.y - centre.y, body.WorldPosition.x - centre.x ) * 180f / MathF.PI;
using ( var a = Game.ActiveScene.AddHook( GameObjectSystem.Stage.StartUpdate, -1000, Hold, "walk", "keys" ) )
using ( var b = Game.ActiveScene.AddHook( GameObjectSystem.Stage.StartFixedUpdate, -1000, Hold, "walk", "keys" ) )
using ( var c = Game.ActiveScene.AddHook( GameObjectSystem.Stage.FinishUpdate, 1000, Record, "walk", "record" ) )
{
	var last = Heading();
	var began = RealTime.Now;
	var progressAt = began; var progress = 0f;
	while ( total < 360f )
	{
		AimAt( centre );
		await Task.Delay( 10, cancellationToken );
		var now = Heading();
		total += MathF.IEEERemainder( now - last, 360f );
		last = now;
		if ( total - progress > 5f ) { progress = total; progressAt = RealTime.Now; }
		if ( RealTime.Now - progressAt > 4 || RealTime.Now - began > 60 ) { failed.Add( $"the walk was blocked after {total:0} degrees" ); break; }
		if ( quarter < 3 && total >= 90f * (quarter + 1) ) { quarter++; Shot(); stalled = 4; }
	}
	walking = false;
}
token.Destroy();
System.IO.File.WriteAllLines( @"__OUT__" + "/__NAME__-frames.csv", trace );
notes.Add( $"{frames} frames, {total:0} degrees at radius {radius:0}; spot drift {drift:0.##} units in all; largest frame step: spot {worstMove:0.##} units, facing {worstTurn:0.##} degrees, size {worstSize * 100:0.##} percent; all frames in __NAME__-frames.csv" );
Check( frames > 60, $"enough frames were recorded ({frames})" );
Check( lost == 0, $"the panel stayed on the part (lost in {lost} frames)" );
Check( moved == 0, $"the panel's spot never stepped (stepped in {moved} frames)" );
Check( drift <= 6f, $"the panel stayed in its spot all the way round (drifted {drift:0.#} units, 6 allowed)" );
Check( turnedBad == 0, $"the panel never turned faster than the walk explains ({turnedBad} frames)" );
Check( sizedBad == 0, $"the panel never changed size faster than the walk explains ({sizedBad} frames)" );
return Report();
'@

# 2. Two parts joined with real clicks, output first and input first, then straight to a third part.
$connect = @'
var third = Device( "Third part" );
OpenByAiming( __AUTO__ );
foreach ( var (name, first, firstPort, second, secondPort, sink) in new[] {
	("output first", "Switch one", "Out", "Lamp one", "On", "Lamp one"),
	("input first", "Lamp two", "On", "Switch two", "Out", "Lamp two") } )
{
	// Whatever the last case left open goes away first.
	tool.GetType().GetMethod( "CancelWire" ).Invoke( tool, null );
	var home = body.WorldPosition;
	body.WorldPosition = home + Vector3.Up * 1500;
	await Task.Delay( 200, cancellationToken );
	body.WorldPosition = home;
	await Task.Delay( 800, cancellationToken );
	if ( !auto ) await Quiet( Device( first ), first );
	if ( !await OnPort( first, firstPort ) ) continue;
	await Click();
	await Task.Delay( 600, cancellationToken );
	if ( !Connecting() ) { failed.Add( $"{name}: the click on {first}.{firstPort} did not reach the tool" ); continue; }
	if ( !await OnPort( second, secondPort ) ) continue;
	var longest = 0f; var frames = 0; var open = 0; var other = 0;
	double arrived = -1, aimedAt = -1;
	var recording = false;
	void Record()
	{
		if ( !recording ) return;
		frames++;
		longest = Math.Max( longest, RealTime.Delta );
		if ( aimedAt < 0 ) return;
		if ( arrived < 0 && On( third ) ) arrived = RealTime.Now - aimedAt;
		if ( RealTime.Now - aimedAt > 0.5 && Aimed() is not null ) open++;
	}
	using ( var hook = Game.ActiveScene.AddHook( GameObjectSystem.Stage.FinishUpdate, 1000, Record, "walk", "connect" ) )
	{
		var began = RealTime.Now;
		recording = true;
		await Click();
		aimedAt = RealTime.Now;
		while ( RealTime.Now - began < 1.2 ) { AimAt( third.GetBounds().Center ); await Task.Delay( 10, cancellationToken ); }
		recording = false;
	}
	Check( Wired( sink ), $"{name}: the two clicks made the wire" );
	if ( !auto )
	{
		Check( !Connecting() && open == 0 && Aimed() is null, $"{name}: after the wire no panel stayed or opened by itself (open in {open} frames after 500 ms, on {Aimed()?.Name ?? "nothing"})" );
		Check( Looked() == third, $"{name}: the third part is the one looked at (looked at {Looked()?.Name ?? "nothing"})" );
		var pressed = RealTime.Now;
		await Press( "MouseMiddle" );
		arrived = -1;
		while ( arrived < 0 && RealTime.Now - pressed < 2 ) { if ( On( third ) ) arrived = RealTime.Now - pressed; else await Task.Delay( 10, cancellationToken ); }
	}
	Check( arrived >= 0 && arrived <= 0.5, $"{name}: the panel reached the third part {(auto ? "by aiming" : "after one middle press")} in {(arrived < 0 ? "never" : $"{arrived * 1000:0} ms")} (500 ms allowed)" );
	notes.Add( $"{name}: longest frame in the second after the connect {longest * 1000:0.0} ms, of {frames} frames" );
}return Report();
'@

# 3. The player walks into a sensor's reach and out again, three times: the Target Finder all round (the sphere sensor),
# with Trace only (the line sensor) and the Range Sensor (a line too). Each has its Speaker within reach, as built in game.
$sensor = @'
async Task WalkTo( Vector3 target )
{
	var token = new GameObject( true, "wire_walk" );
	void Hold()
	{
		if ( !token.IsValid() ) return;
		var way = (target - body.WorldPosition).WithZ( 0 );
		controller.EyeAngles = new Angles( 0, MathF.Atan2( way.y, way.x ) * 180f / MathF.PI, 0 );
		Sandbox.Input.AnalogMove = way.Length < 6f ? Vector3.Zero : new Vector3( Math.Clamp( way.Length / 40f, 0.25f, 1f ), 0, 0 );
	}
	using var a = Game.ActiveScene.AddHook( GameObjectSystem.Stage.StartUpdate, -1000, Hold, "walk", "keys" );
	using var b = Game.ActiveScene.AddHook( GameObjectSystem.Stage.StartFixedUpdate, -1000, Hold, "walk", "keys" );
	var until = RealTime.Now + 8;
	while ( (target - body.WorldPosition).WithZ( 0 ).Length >= 8f && RealTime.Now < until ) await Task.Delay( 20, cancellationToken );
	token.Destroy();
	var short_ = (target - body.WorldPosition).WithZ( 0 ).Length;
	if ( short_ >= 16f ) failed.Add( $"the walk stopped {short_:0} units short" );
}
(bool Sensed, int Played, bool Active) Read()
{
	var text = Game.Scripting.Run<string>( "var all = Game.ActiveScene.GetAllComponents<CircuitComponent>(); var sensor = all.First( x => x.WireLabel == \"__SENSOR__\" ); var speaker = (CircuitSoundEmitter)all.First( x => x.WireLabel == \"__SPEAKER__\" ); return $\"{sensor.Output( \"__PORT__\" ).IsOn}|{speaker.Played}|{speaker.Output( \"Active\" ).IsOn}\";" ).Split( '|' );
	return (bool.Parse( text[0] ), int.Parse( text[1] ), bool.Parse( text[2] ));
}
var outside = new Vector3( __OUTSIDE__ );
var inside = new Vector3( __INSIDE__ );
body.WorldPosition = outside;
await Task.Delay( 1500, cancellationToken );
var start = Read();
Check( !start.Sensed && !start.Active, "before anyone enters, the sensor and the Speaker are off" );
for ( var round = 1; round <= 3; round++ )
{
	var before = Read().Played;
	await WalkTo( inside );
	await Task.Delay( 1500, cancellationToken );
	var there = Read();
	Check( there.Sensed && there.Active && there.Played == before + 1, $"entry {round}: sensed={there.Sensed}, Speaker on={there.Active}, triggered {there.Played - before} time(s)" );
	await WalkTo( outside );
	await Task.Delay( 1500, cancellationToken );
	var gone = Read();
	Check( !gone.Sensed && !gone.Active && gone.Played == there.Played, $"leaving {round}: sensed={gone.Sensed}, Speaker on={gone.Active}" );
}
return Report();
'@

# 4. Two devices on one another: the panel is open on the back one, the aim goes to the front one, then to one of the
# front one's port cards, which is clicked. Judged only by which device has the panel, as the player sees it.
$stacked = @'
var back = Device( "__BACK__" );
var front = Device( "__FRONT__" );
if ( back is null || front is null ) { failed.Add( "a device is missing" ); return Report(); }
var wiring = __WIRE__;
OpenByAiming( false );
tool.GetType().GetMethod( "CancelWire" ).Invoke( tool, null );
void Picture()
{
	var bitmap = new Bitmap( 1920, 1080 );
	try
	{
		camera.RenderToBitmap( bitmap, true );
		System.IO.File.WriteAllBytes( @"__OUT__" + "/__NAME__.png", bitmap.ToPng() );
	}
	finally { bitmap.Dispose(); }
}
if ( wiring )
{
	if ( !await OnPort( "Wire source", "Out" ) ) return Report();
	await Click();
	await Task.Delay( 600, cancellationToken );
	if ( !Connecting() ) { failed.Add( "the click that starts a wire did not reach the tool" ); return Report(); }
}
// A point of the back device that the front one does not cover.
Vector3 Aside( GameObject part, float side ) => new( 0, part.GetBounds().Size.y * side, 0 );
if ( !wiring ) await Quiet( back, "__BACK__", Aside( back, __SIDE__f ) );
if ( !await Focus( back, 2, Aside( back, __SIDE__f ) ) )
{
	var other = "__OTHER__".Length > 0 ? Device( "__OTHER__" ) : null;
	if ( other is null || !await Focus( other, 2 ) ) { failed.Add( $"the panel would not open on the back device (looked at {Looked()?.Name ?? "nothing"})" ); Picture(); return Report(); }
	notes.Add( "the panel would not open on __BACK__, so it started on __OTHER__ instead" );
}
await Task.Delay( 700, cancellationToken );

// With a wire the aimed part opens by itself; without one the aim only names it, and one press opens it.
var began = RealTime.Now;
if ( !wiring )
{
	var behind = Aimed();
	double named = -1;
	var switched = false;
	while ( RealTime.Now - began < 1 )
	{
		AimAt( front.GetBounds().Center );
		await Task.Delay( 10, cancellationToken );
		if ( named < 0 && Looked() == front ) named = RealTime.Now - began;
		switched |= Aimed() != behind;
	}
	Check( named >= 0 && named <= 0.5, $"the front device was the one looked at after {(named < 0 ? "never" : $"{named * 1000:0} ms")} (500 ms allowed)" );
	Check( !switched, "aiming at the front device did not move the open panel" );
	began = RealTime.Now;
	await Press( "MouseMiddle" );
}
double took = -1;
while ( took < 0 && RealTime.Now - began < 2 )
{
	AimAt( front.GetBounds().Center );
	if ( On( front ) ) took = RealTime.Now - began;
	else await Task.Delay( 10, cancellationToken );
}
Check( took >= 0 && took <= 0.5, $"the front device had the panel {(wiring ? "by aiming" : "after one middle press")} in {(took < 0 ? "never (2 s)" : $"{took * 1000:0} ms")} (500 ms allowed)" );
if ( took < 0 ) { Picture(); return Report(); }await Task.Delay( 500, cancellationToken );

// An input card while a wire waits for one, else an output card, else whatever it has.
var drawn = Cards();
var inputs = ((System.Collections.IEnumerable)Get( Get( Get( tool, "Aimed" ), "Ports" ), "Inputs" )).Cast<object>().Select( x => (string)Get( x, "Id" ) ).ToHashSet();
if ( drawn.Count == 0 ) { failed.Add( "the panel has no port cards" ); Picture(); return Report(); }
var port = drawn.Keys.OrderBy( x => inputs.Contains( x ) == wiring ? 0 : 1 ).First();
var away = 0; var after = 0;
string went = null;
var clicked = false;
void Watch()
{
	if ( clicked ) { if ( !On( front ) ) after++; return; }
	if ( On( front ) ) return;
	away++;
	went ??= Aimed()?.Name ?? "nothing";
}
var made = false;
using ( var hook = Game.ActiveScene.AddHook( GameObjectSystem.Stage.FinishUpdate, 1000, Watch, "walk", "stacked" ) )
{
	AimAt( drawn[port] );
	await Task.Delay( 500, cancellationToken );
	var on = AimedPort();
	Check( on == port, $"the crosshair rested on the {port} card (on {on ?? "no card"})" );
	Check( away == 0, $"the panel stayed on the front device under its card (away in {away} frames, first to {went})" );
	Picture();
	clicked = true;
	await Click();
	await Task.Delay( 800, cancellationToken );
	made = wiring && !Connecting();
}
if ( made )
	Check( Aimed() is null, $"the click finished the wire and no panel stayed open (on {Aimed()?.Name ?? "nothing"})" );
else
{
	Check( after == 0, $"the panel stayed on the front device through the click on {port} (away in {after} frames)" );
	if ( !wiring ) Check( Connecting(), $"the click on {port} reached the tool and started a wire" );
}return Report();
'@


function Test-Circle( [string] $Name, [string] $Label, [bool] $Large ) {
	Use-PictureTool 'circuit_wire'
	$stage = if ( $Large ) { @'
CircuitLimits.Reset();
Look( new Vector3( 40, 0, 0 ), new Vector3( 200, 0, 60 ) );
var made = CircuitHost.Hooks().Spawn( new CircuitSpawnRequest { Caller = me, Entry = "display.text_screen", Label = "Walk large", TvScale = 2f,
	Surface = new Transform( new Vector3( 200, 0, 60 ), Rotation.LookAt( new Vector3( -1, 0, 0 ) ) ) } );
if ( made is null || !made.Ok ) return "FAILED screen: " + made?.Reason;
Own( made.Object );
return Done();
'@ } else { @'
Look( new Vector3( 80, 0, 0 ), new Vector3( 200, 0, 50 ) );
Part( "input.button", "Walk small", new Vector3( 200, 0, 50 ), new Vector3( -1, 0, 0 ) );
return Done();
'@ }
	Invoke-Stage $stage
	Start-Sleep -Seconds 2
	Show-Report $Name ( Invoke-Live $circle @{ LABEL = $Label; LARGE = "$Large".ToLowerInvariant(); NAME = $Name; OUT = $script:PictureFolder.Replace( '\', '/' ) } )
	foreach ( $n in 1..4 ) { Test-Picture $Name "$Name-$n" }
}

# A picture counts only if it was written at the full size.
function Test-Picture( [string] $Set, [string] $Name ) {
	$file = Join-Path $script:PictureFolder "$Name.png"
	$wrong = $null
	if ( -not ( Test-Path -LiteralPath $file ) ) { $wrong = 'is missing' }
	else {
		$bytes = [IO.File]::ReadAllBytes( $file )
		if ( $bytes[18] * 256 + $bytes[19] -ne 1920 -or $bytes[22] * 256 + $bytes[23] -ne 1080 ) { $wrong = 'has the wrong size' }
	}
	if ( $wrong ) { $script:Failed.Add( "$Set`: picture $Name $wrong" ); Say "FAIL | $Set | picture $Name $wrong" }
	else { $script:Taken.Add( $Name ) }
}

$joined = @'
Look( Vector3.Zero, new Vector3( 200, 0, 50 ) );
var ids = new[] { "input.button", "display.lamp", "input.button", "display.lamp", "input.button" };
var labels = new[] { "Switch one", "Lamp one", "Third part", "Lamp two", "Switch two" };
for ( var i = 0; i < ids.Length; i++ ) Part( ids[i], labels[i], new Vector3( 200, 140 - 70 * i, 50 ), new Vector3( -1, 0, 0 ) );
return Done();
'@
$sets = [ordered]@{
	small = { Test-Circle 'small' 'Walk small' $false }
	large = { Test-Circle 'large' 'Walk large' $true }
	connect = {
		Use-PictureTool 'circuit_wire'
		Invoke-Stage $joined
		Start-Sleep -Seconds 2
		Show-Report 'connect' ( Invoke-Live $connect @{ AUTO = 'false' } )
	}
	auto = {
		Use-PictureTool 'circuit_wire'
		Invoke-Stage $joined
		Start-Sleep -Seconds 2
		Show-Report 'auto connect' ( Invoke-Live $connect @{ AUTO = 'true' } )
	}
	sensors = {
		Use-PictureTool 'circuit_wire'
		Invoke-Stage @'
Look( Vector3.Zero, new Vector3( 100, 0, 40 ) );
var up = Vector3.Up;
// The beams run towards +y, across the path the player walks.
var across = new Vector3( 0, 1, 0 );
var sphere = Part( "sensor.target_finder", "Sphere sensor", new Vector3( 220, 300, 12 ), up );
var sphereSpeaker = Part( "display.sound_emitter", "Sphere speaker", new Vector3( 280, 300, 12 ), up );
var beam = Part( "sensor.target_finder", "Line sensor", new Vector3( 160, -350, 36 ), across );
// In the beam, past the path: the finder must not count the Speaker it is wired to.
var beamSpeaker = Part( "display.sound_emitter", "Line speaker", new Vector3( 160, -150, 36 ), up );
var ranger = Part( "sensor.ranger", "Range sensor", new Vector3( 380, -350, 36 ), across );
var rangeSpeaker = Part( "display.sound_emitter", "Range speaker", new Vector3( 450, -350, 12 ), up );
if ( sphere is CircuitTargetFinder all ) all.Range = 120;
if ( beam is CircuitTargetFinder line ) { line.TraceOnly = true; line.Range = 250; }
if ( ranger is CircuitRanger range ) range.Range = 150;
Wire( sphere, "Found", sphereSpeaker, "Play" );
Wire( beam, "Found", beamSpeaker, "Play" );
Wire( ranger, "Hit", rangeSpeaker, "Play" );
return Done();
'@
		Start-Sleep -Seconds 2
		Show-Report 'sphere sensor' ( Invoke-Live $sensor @{ SENSOR = 'Sphere sensor'; SPEAKER = 'Sphere speaker'; PORT = 'Found'; OUTSIDE = '220, 80, 0'; INSIDE = '220, 250, 0' } )
		Show-Report 'line sensor' ( Invoke-Live $sensor @{ SENSOR = 'Line sensor'; SPEAKER = 'Line speaker'; PORT = 'Found'; OUTSIDE = '100, -275, 0'; INSIDE = '160, -275, 0' } )
		Show-Report 'range sensor' ( Invoke-Live $sensor @{ SENSOR = 'Range sensor'; SPEAKER = 'Range speaker'; PORT = 'Hit'; OUTSIDE = '300, -275, 0'; INSIDE = '380, -275, 0' } )
	}
	stacked = {
		# A frozen door slab facing the player, with the fading door on it and a button and a keypad mounted on its face.
		$door = @'
Look( new Vector3( 40, 0, 0 ), new Vector3( 150, 0, 56 ) );
var slab = Box( "walk_door", new Vector3( 150, 0, 56 ), new Vector3( 10, 120, 110 ), new Color( 0.45f, 0.5f, 0.55f ) );
CircuitLimits.Reset();
var fade = CircuitHost.Hooks().Spawn( new CircuitSpawnRequest { Caller = me, Entry = "control.fading_door", WeldTo = slab,
	Surface = new Transform( new Vector3( 145, 0, 56 ), Rotation.LookAt( new Vector3( -1, 0, 0 ) ) ) } );
var device = slab.GetComponent<CircuitFadingDoor>();
if ( fade is null || !fade.Ok || !device.IsValid() ) return "FAILED fading door: " + fade?.Reason;
device.WireLabel = "Fading door";
device.Activation = CircuitDoorActivation.Hold;
Part( "input.button", "Door button", new Vector3( 145, 40, 45 ), new Vector3( -1, 0, 0 ), slab );
Part( "input.keypad", "Door keypad", new Vector3( 145, -40, 55 ), new Vector3( -1, 0, 0 ), slab );
var opener = Part( "input.constant", "Door opener", new Vector3( 150, -130, 30 ), new Vector3( -1, 0, 0 ) ) as CircuitConstant;
if ( opener.IsValid() ) { opener.Value = __OPEN__; opener.RunEvaluate(); }
Wire( opener, "Out", device, "Open" );
'@
		$lamp = @'
Look( new Vector3( 60, 0, 0 ), new Vector3( 150, 0, 50 ) );
var gate = Part( "gate.or", "Back gate", new Vector3( 150, 0, 50 ), new Vector3( -1, 0, 0 ) );
if ( gate.IsValid() ) Part( "display.lamp", "Front lamp", new Vector3( gate.GameObject.GetBounds().Mins.x, gate.GameObject.GetBounds().Size.y * 0.6f, 50 ), new Vector3( -1, 0, 0 ), gate.GameObject );
'@
		# The second gate's back lies against the first one's face, half a gate to the side.
		$gates = @'
Look( new Vector3( 60, 0, 0 ), new Vector3( 150, 0, 50 ) );
var one = Part( "gate.or", "Back gate", new Vector3( 150, 0, 50 ), new Vector3( -1, 0, 0 ) );
if ( one.IsValid() ) Part( "gate.and", "Front gate", new Vector3( one.GameObject.GetBounds().Mins.x, one.GameObject.GetBounds().Size.y * 0.6f, 50 ), new Vector3( -1, 0, 0 ) );
'@
		$source = @'

Part( "input.constant", "Wire source", new Vector3( 150, 140, 45 ), new Vector3( -1, 0, 0 ) );
return Done();
'@
		$cases = @(
			@{ Name = 'door-closed-button'; Stage = $door.Replace( '__OPEN__', '0' ); Back = 'Fading door'; Front = 'Door button'; Other = 'Door keypad'; Side = 0 }
			@{ Name = 'door-closed-keypad'; Stage = $door.Replace( '__OPEN__', '0' ); Back = 'Fading door'; Front = 'Door keypad'; Other = 'Door button'; Side = 0 }
			@{ Name = 'door-open-button'; Stage = $door.Replace( '__OPEN__', '1' ); Back = 'Fading door'; Front = 'Door button'; Other = 'Door keypad'; Side = 0 }
			@{ Name = 'door-open-keypad'; Stage = $door.Replace( '__OPEN__', '1' ); Back = 'Fading door'; Front = 'Door keypad'; Other = 'Door button'; Side = 0 }
			@{ Name = 'lamp-on-gate'; Stage = $lamp; Back = 'Back gate'; Front = 'Front lamp'; Other = ''; Side = -0.35 }
			@{ Name = 'touching-gates'; Stage = $gates; Back = 'Back gate'; Front = 'Front gate'; Other = ''; Side = -0.35 }
		)
		foreach ( $case in $cases ) {
			foreach ( $wire in $false, $true ) {
				$name = "stacked-$( $case.Name )$( if ( $wire ) { '-wiring' } )"
				try {
					Invoke-PictureScene 'clear' | Out-Null
					Use-PictureTool 'circuit_wire'
					Invoke-Stage ( $case.Stage + $source )
					Start-Sleep -Seconds 2
					Show-Report $name ( Invoke-Live $stacked @{ BACK = $case.Back; FRONT = $case.Front; OTHER = $case.Other; SIDE = "$( $case.Side )"
						WIRE = "$wire".ToLowerInvariant(); NAME = $name; OUT = $script:PictureFolder.Replace( '\', '/' ) } )
					Test-Picture $name $name
				}
				catch { $script:Failed.Add( "$name`: $_" ); Say "FAIL | $name | $_" }
				# Taking the parts away also drops a wire that is still waiting.
				finally { Invoke-PictureScene 'clear' | Out-Null }
			}
		}
	}
}

$unknown = @( $Only | Where-Object { $_ -and -not $sets.Contains( $_ ) } )
if ( $unknown.Count ) { throw "Unknown set: $( $unknown -join ', ' )" }
New-Item -ItemType Directory -Force $script:PictureFolder | Out-Null
Get-ChildItem $script:PictureFolder -File | Where-Object { $_.Extension -in '.png', '.csv', '.txt' } | Remove-Item

$failure = $null
try {
	Invoke-PictureSession 'wire-walk' {
		$script:Lines.Clear()
		foreach ( $name in @( $sets.PSBase.Keys ) ) {
			if ( -not $Only -or $name -in $Only ) { Step-Picture $name $sets[$name] }
		}
	}
}
catch { $failure = "$_" }
if ( $failure ) { Say "RESULT: FAIL`n$failure" } else { Say 'RESULT: PASS' }
[IO.File]::WriteAllLines( ( Join-Path $script:PictureFolder 'results.txt' ), $script:Lines )
if ( $failure ) { exit 1 }
