// The eyedropper has read the finished block. The plain one beside it is aimed at and shows the preview.
var tool = (HeldTool() as SurfaceTool);
var source = scene.Children.First( x => x.Name == "workshop_target" );
source.WorldPosition = new Vector3( 200, 80, source.WorldPosition.z );
tool.Slot = -1;
tool.Preview = true;
if ( !tool.Pick( source, null, 0 ) ) return "FAILED nothing was picked up";
var target = Stand( "models/citizen_props/crate01.vmdl", 200, -10, 20 );
target.Name = "workshop_plain";
Look( Vector3.Zero, new Vector3( 200, -10, 20 ) );
return Done();
