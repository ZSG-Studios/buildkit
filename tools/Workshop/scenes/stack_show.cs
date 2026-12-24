// One Stack example for the Workshop gallery, in the testing scene: "place" sets the source prop, the tool's settings
// and lets the tool's own host action make the real copies; "frame" points the free camera at what stands there.
// circle and spiral are seen by the player, with the tool menu on the right; tower and colour by the free camera.
var stage = "__STAGE__";
var shape = "__SHAPE__";
var tool = (HeldTool() as StackTool);
if ( tool is null ) return "FAILED Stack is not out";

if ( stage == "frame" )
{
	// Looking away puts the tool's own preview out of the picture.
	Look( Vector3.Zero, new Vector3( -400, 0, 300 ) );
	var all = scene.Children.Where( x => x.IsValid() && x.Components.Get<Prop>() is not null ).ToList();
	if ( all.Count < 3 ) return "FAILED only " + all.Count + " props stand there";
	var box = all[0].GetBounds();
	foreach ( var go in all ) box = box.AddBBox( go.GetBounds() );
	var reach = MathF.Max( box.Size.Length, 90f );
	var from = shape == "colour" ? new Vector3( -0.85f, -0.3f, 0.42f ) : new Vector3( -0.75f, -0.55f, 0.2f );
	var far = reach * ( shape == "tower" ? 1.7f : 1.3f );
	var side = Enumerable.Range( 0, 8 ).Select( i => Rotation.FromYaw( i * 45 ) * from.Normal )
		.OrderByDescending( d => scene.Trace.Ray( box.Center + d * reach * 0.7f, box.Center + d * far ).WithoutTags( "player" ).Run().Hit ? 0 : 1 ).First();
	Camera( box.Center + side * far, box.Center, shape == "tower" ? 72 : 55 );
	return Done();
}

foreach ( var old in scene.Children.Where( x => x.IsValid() && x.Components.Get<Prop>() is not null ).ToArray() ) old.DestroyImmediate();

var crate = "models/citizen_props/crate01.vmdl";
var direction = StackDirection.Left;
var offset = Vector3.Zero;
var turn = new Angles( 0, 0, 0 );
var count = 9;
var stand = Vector3.Zero;
Vector3 middle;
GameObject source;
if ( shape == "circle" )
{
	turn = new Angles( 0, -36, 0 );
	source = Stand( crate, 230, 0, 0 );
	middle = new Vector3( 305, 0, 20 );
	// Looked down on from a block, so the whole ring shows.
	Box( "perch", new Vector3( 0, 0, 32 ), new Vector3( 48, 48, 64 ), new Color( 0.45f, 0.42f, 0.38f ) );
	stand = new Vector3( 0, 0, 65 );
}
else if ( shape == "spiral" )
{
	direction = StackDirection.Front;
	offset = new Vector3( 0, 0, 14 );
	turn = new Angles( 0, 36, 0 );
	source = Box( "tread", new Vector3( 280, 0, 4 ), new Vector3( 24, 58, 8 ), new Color( 0.95f, 0.42f, 0.12f ) );
	source.GetComponent<Prop>().Tint = new Color( 0.95f, 0.42f, 0.12f );
	middle = new Vector3( 280, 39, 60 );
}
else if ( shape == "tower" )
{
	direction = StackDirection.Up;
	turn = new Angles( 0, 11, 0 );
	count = 6;
	source = Stand( crate, 300, 0, 0 );
	middle = source.WorldPosition;
}
else
{
	offset = new Vector3( 0, 10, 0 );
	count = 6;
	source = Stand( crate, 300, -150, 0 );
	source.GetComponent<Prop>().Tint = new Color( 0.1f, 0.55f, 0.9f );
	middle = source.WorldPosition;
}

tool.Count = count;
tool.Direction = direction;
tool.Space = StackSpace.Prop;
tool.Offset = offset;
tool.Turn = turn;
tool.RotatePerItem = turn != new Angles( 0, 0, 0 );

Look( stand, source.WorldPosition );
var request = StackRequest.From( count, (int)direction, (int)StackSpace.Prop, offset, turn, tool.RotatePerItem,
	true, (int)StackWeld.None, false, true, true, false );
var refusal = tool.Act( me, source, request );
if ( refusal is not null ) return "FAILED Stack refused: " + refusal.Reason;

// The menu takes the right third, so the player looks past the shape's right side. The aim then rests on bare floor and
// the tool draws no preview over the real copies.
var eye = stand + Vector3.Up * ( player.EyeTransform.Position.z - player.WorldPosition.z );
var past = eye + Rotation.FromYaw( -18 ) * ( middle - eye );
Look( stand, past );
return Done();
