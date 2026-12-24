// The preview runs to the left, clear of the menu on the right.
var shape = "__SHAPE__";
var tool = (HeldTool() as StackTool);
if ( tool is null ) return "FAILED Stack is not out";
tool.Direction = StackDirection.Left;
tool.Space = StackSpace.Prop;
tool.Offset = shape == "stairs" ? new Vector3( 0, 0, 9 ) : Vector3.Zero;
tool.Turn = shape == "curve" ? new Angles( 0, -12, 0 ) : new Angles( 0, 0, 0 );
tool.RotatePerItem = shape == "curve";
tool.Count = shape == "row" ? 5 : shape == "stairs" ? 7 : 14;
if ( shape == "row" ) Stand( "models/citizen_props/crate01.vmdl", 230, -20, 0 );
else Box( "slab", new Vector3( 230, -20, shape == "stairs" ? 5 : 20 ), shape == "stairs" ? new Vector3( 60, 26, 9 ) : new Vector3( 10, 32, 40 ), new Color( 0.76f, 0.6f, 0.42f ) );
// The curve is looked down on from a block, so its whole bend shows.
var from = Vector3.Zero;
if ( shape == "curve" )
{
	Box( "perch", new Vector3( 0, 0, 32 ), new Vector3( 48, 48, 64 ), new Color( 0.45f, 0.42f, 0.38f ) );
	from = new Vector3( 0, 0, 65 );
}
Look( from, new Vector3( 230, -20, shape == "stairs" ? 7 : 18 ) );
return Done();
