// A drivable car: frame, four wheels, chair, Pod Controller and a chip that turns the driver's keys into drive and steer.
Look( new Vector3( -200, 0, 0 ), new Vector3( 160, 0, 20 ) );
var at = new Vector3( 160, 0, 17 );
var frame = new GameObject( false, "workshop_car" );
frame.WorldPosition = at;
frame.Tags.Add( "removable" );
frame.AddComponent<BoxCollider>().Scale = new Vector3( 100, 44, 8 );
frame.AddComponent<Rigidbody>().MassOverride = 100;
var shell = new GameObject( frame, true, "shell" );
shell.LocalScale = new Vector3( 100, 44, 8 ) / 50f;
var skin = shell.AddComponent<ModelRenderer>();
skin.Model = Model.Load( "models/dev/box.vmdl" );
skin.MaterialOverride = Material.Load( "materials/sbox/floor/wooden_flooring_a.vmat" );
// Painted rails and bumpers around the wooden deck. For the picture only: they have no collider.
void Trim( Vector3 at, Vector3 size )
{
	var rail = new GameObject( frame, true, "rail" );
	rail.LocalPosition = at;
	rail.LocalScale = size / 50f;
	var paint = rail.AddComponent<ModelRenderer>();
	paint.Model = Model.Load( "models/dev/box.vmdl" );
	paint.MaterialOverride = Material.Load( "materials/default/white.vmat" );
	paint.Tint = new Color( 0.42f, 0.04f, 0.03f );
}
foreach ( var side in new[] { 20.5f, -20.5f } ) Trim( new Vector3( 0, side, 5 ), new Vector3( 100, 3, 4 ) );
foreach ( var end in new[] { 51f, -51f } ) Trim( new Vector3( end, 0, 1 ), new Vector3( 4, 44, 12 ) );
Own( frame );
var wheels = new List<CircuitComponent>();
foreach ( var x in new[] { 36f, -36f } )
	foreach ( var side in new[] { 1f, -1f } )
		wheels.Add( Part( "physics.wheel", (x > 0 ? "Front " : "Rear ") + (side > 0 ? "left" : "right"), at + new Vector3( x, side * 22, 0 ), Vector3.Left * side, frame ) );
var top = at + Vector3.Up * 4;
var chair = GameObject.Clone( "entities/sents/chairs/plastic-chair.prefab", new CloneConfig { Transform = new Transform( top + new Vector3( -14, 0, 0 ) ), StartEnabled = true } );
Own( chair );
foreach ( var body in chair.Components.GetAll<Rigidbody>( FindMode.EverythingInSelfAndDescendants ) ) body.MassOverride = 10;
CircuitPhysics.Join( chair, frame, true );
var pod = Part( "input.pod", "Driver", top + new Vector3( 16, 12, 0 ), Vector3.Up, frame );
var chip = Chip( "Car control", "@name Car Control\n@inputs Forward Backward Left Right\n@outputs Drive Turn\n\nDrive = Forward - Backward\nTurn = Right - Left\n",
	top + new Vector3( 34, -8, 0 ), Vector3.Up, frame );
foreach ( var key in new[] { "Forward", "Backward", "Left", "Right" } ) Wire( pod, key, chip, key );
for ( var i = 0; i < wheels.Count; i++ )
{
	Wire( chip, "Drive", wheels[i], "Throttle" );
	Wire( pod, "Jump", wheels[i], "Brake" );
	if ( i < 2 ) Wire( chip, "Turn", wheels[i], "Steer" );
}
// Vector Thrusters at the back and two lamps lit at the front.
foreach ( var side in new[] { 11f, -11f } )
{
	var boost = Part( "physics.vector_thruster", side > 0 ? "Boost left" : "Boost right", at + new Vector3( -53, side, 1 ), Vector3.Backward, frame );
	Wire( chip, "Drive", boost, "Multiplier" );
}
var power = Part( "input.constant", "Lights", top + new Vector3( 36, 12, 0 ), Vector3.Up, frame );
if ( power is CircuitConstant constant ) constant.Value = 1;
foreach ( var side in new[] { 11f, -11f } )
{
	var head = Part( "display.lamp", "Headlight", at + new Vector3( 53, side, 1 ), Vector3.Forward, frame );
	Wire( power, "Out", head, "On" );
}
return Done();
