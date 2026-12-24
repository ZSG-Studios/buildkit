// A guard post: floor, back, roof, crate, chair, a switch and a lamp. The Blueprint tool copies the area around it.
var floor = Box( "post_floor", new Vector3( 190, 75, 3 ), new Vector3( 90, 90, 6 ), new Color( 0.45f, 0.42f, 0.38f ) );
var back = Box( "post_back", new Vector3( 233, 75, 51 ), new Vector3( 4, 90, 90 ), new Color( 0.32f, 0.46f, 0.56f ) );
Box( "post_roof", new Vector3( 190, 75, 98 ), new Vector3( 96, 96, 4 ), new Color( 0.7f, 0.42f, 0.24f ) );
foreach ( var y in new[] { 32f, 118f } ) Box( "post_leg", new Vector3( 148, y, 51 ), new Vector3( 4, 4, 90 ), new Color( 0.25f, 0.28f, 0.3f ) );
Stand( "models/sbox/home/wooden_chair/wooden_chair.vmdl", 200, 95, 180, 6 );
Stand( "models/citizen_props/crate01.vmdl", 205, 50, 0, 6 );
var button = Part( "input.button", "Light", new Vector3( 231, 100, 58 ), Vector3.Backward, back );
var lamp = Part( "display.lamp", "Post light", new Vector3( 231, 75, 78 ), Vector3.Backward, back );
Wire( button, "Out", lamp, "On" );
if ( button is CircuitButton light ) { light.Toggle = true; light.Push( true ); }
var tool = (HeldTool() as BlueprintTool);
if ( tool is null ) return "FAILED Blueprint is not out";
tool.AreaSelect = true;
tool.AreaSize = 224;
tool.AreaConnected = true;
tool.PasteAtOriginal = false;
Look( Vector3.Zero, new Vector3( 190, 75, 6 ) );
// The Colour tool colours a prop through Prop.Tint, which is what a copy carries.
foreach ( var go in scene.Children.Where( x => x.Tags.Has( Mark ) && x.Name.StartsWith( "post_" ) ) )
	if ( go.GetComponent<Prop>() is { } prop && go.GetComponentInChildren<ModelRenderer>() is { } drawn ) prop.Tint = drawn.Tint;
return Done();
