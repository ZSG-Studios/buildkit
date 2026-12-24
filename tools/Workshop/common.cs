// In front of every scenes/*.cs body. The player stands at the origin and looks along +x; +y is to their left.
var scene = Game.ActiveScene;
var me = Connection.Local;
var player = Player.FindLocalPlayer();
if ( !player.IsValid() ) return "FAILED no player";
var problems = new List<string>();
var Mark = "workshop_picture";

GameObject Own( GameObject go )
{
	go.Tags.Add( Mark );
	Ownable.Set( go, me );
	go.NetworkSpawn( true, null );
	return go;
}
GameObject Frozen( string name, Model model, Transform pose, bool solid )
{
	if ( model is null || model.IsError ) { problems.Add( "missing model for " + name ); model = Model.Load( "models/dev/box.vmdl" ); }
	var go = new GameObject( false, name );
	go.WorldTransform = pose;
	go.Tags.Add( "removable" );
	go.AddComponent<Prop>().Model = model;
	if ( solid )
	{
		var box = go.AddComponent<BoxCollider>();
		box.Scale = model.Bounds.Size;
		box.Center = model.Bounds.Center;
	}
	go.AddComponent<Rigidbody>().MotionEnabled = false;
	Own( go );
	foreach ( var body in go.GetComponentsInChildren<Rigidbody>( true ) ) body.MotionEnabled = false;
	return go;
}
void Paint( GameObject go, string material, Color tint )
{
	foreach ( var renderer in go.GetComponentsInChildren<ModelRenderer>( true ) )
	{
		if ( material != "" ) renderer.MaterialOverride = Material.Load( material );
		renderer.Tint = tint;
	}
}
// A frozen box, by its middle and size.
GameObject Box( string name, Vector3 centre, Vector3 size, Color tint, string material = "materials/default/white.vmat" )
{
	var go = Frozen( name, Model.Load( "models/dev/box.vmdl" ), new Transform( centre, Rotation.Identity, size / 50f ), true );
	Paint( go, material, tint );
	return go;
}
// A shipped prop standing on the ground (or at height z), centred on x and y.
GameObject Stand( string path, float x, float y, float yaw, float z = 0 )
{
	var model = Model.Load( path );
	var turn = Rotation.FromYaw( yaw );
	var middle = model is null ? Vector3.Zero : turn * model.Bounds.Center.WithZ( 0 );
	var foot = model is null ? 0 : model.Bounds.Mins.z;
	return Frozen( path.Substring( path.LastIndexOf( '/' ) + 1 ), model, new Transform( new Vector3( x, y, z - foot ) - middle, turn ), false );
}
void Look( Vector3 from, Vector3 at )
{
	var height = player.EyeTransform.Position.z - player.WorldPosition.z;
	player.WorldPosition = from;
	var body = player.GetComponent<Rigidbody>();
	if ( body.IsValid() ) body.Velocity = Vector3.Zero;
	player.Controller.EyeAngles = Rotation.LookAt( at - from.WithZ( from.z + height ) ).Angles();
}
void Camera( Vector3 from, Vector3 at, float fov )
{
	foreach ( var old in scene.Children.Where( x => x.Name == "workshop_camera" ).ToArray() ) old.DestroyImmediate();
	var go = new GameObject( true, "workshop_camera" );
	go.WorldPosition = from;
	go.WorldRotation = Rotation.LookAt( at - from );
	var camera = go.AddComponent<CameraComponent>();
	camera.IsMainCamera = false;
	camera.FovAxis = CameraComponent.Axis.Horizontal;
	camera.FieldOfView = fov;
	camera.ZNear = 1;
	camera.ZFar = 20000;
}
// A Circuit part on a surface, through the host's own placement. A null support freezes it in place.
CircuitComponent Part( string id, string label, Vector3 at, Vector3 normal, GameObject support = null )
{
	CircuitLimits.Reset();
	var made = CircuitHost.Hooks().Spawn( new CircuitSpawnRequest { Caller = me, Entry = id, Label = label, WeldTo = support,
		Surface = new Transform( at, Rotation.LookAt( normal, MathF.Abs( normal.z ) > 0.5f ? Vector3.Forward : Vector3.Up ) ) } );
	if ( made is null || !made.Ok ) { problems.Add( id + ": " + made?.Reason ); return null; }
	return Own( made.Object ).GetComponent<CircuitComponent>();
}
CircuitComponent Chip( string label, string source, Vector3 at, Vector3 normal, GameObject support )
{
	CircuitLimits.Reset();
	var made = CircuitChipHost.Hooks().Upload( new CircuitChipRequest { Caller = me, Bundle = new CircuitChipBundle { Source = source }.Pack(), WeldTo = support,
		Surface = new Transform( at, Rotation.LookAt( normal, MathF.Abs( normal.z ) > 0.5f ? Vector3.Forward : Vector3.Up ) ) } );
	if ( made is null || !made.Ok ) { problems.Add( "chip: " + made?.Reason ); return null; }
	var part = Own( made.Object ).GetComponent<CircuitComponent>();
	part.WireLabel = label;
	return part;
}
void Wire( CircuitComponent from, string output, CircuitComponent to, string input )
{
	if ( from is null || to is null ) { problems.Add( "no wire " + output + " to " + input ); return; }
	CircuitLimits.Reset();
	var made = CircuitHost.Hooks().Link( new CircuitLinkRequest { Caller = me, Source = from, Output = output, Target = to, Input = input } );
	if ( made is null || !made.Ok ) problems.Add( output + " to " + input + ": " + made?.Reason );
}
void AimFeed( CircuitComponent part, Vector3 at )
{
	if ( part is CircuitFeedCamera feed ) feed.AimOffset = feed.WorldRotation.Inverse * Rotation.LookAt( at - feed.WorldPosition );
}
ToolMode HeldTool() => player.GetComponent<PlayerInventory>().GetWeapon<Toolgun>()?.GetCurrentMode();
string Done() => problems.Count == 0 ? "ok" : "FAILED " + string.Join( "; ", problems );
