// Two crates, one out of line. The marks are on the front top corners that should meet.
var path = "models/citizen_props/crate01.vmdl";
var fixedCrate = Stand( path, 190, 60, 0 );
var loose = Stand( path, 165, -5, 0 );
loose.Name = "workshop_loose";
Look( Vector3.Zero, new Vector3( 180, -10, 25 ) );
var tool = (HeldTool() as AlignTool);
if ( tool is null ) return "FAILED Align is not out";
tool.Constructs.Clear();
tool.PickMode = AlignPickMode.HitPosition;
tool.Action = AlignActionMode.MoveToPoint;
tool.SourceSlot = tool.TargetSlot = 0;
var bounds = Model.Load( path ).Bounds;
void Pick( GameObject crate, float y )
{
	var corner = crate.WorldTransform.PointToWorld( new Vector3( bounds.Mins.x, y, bounds.Maxs.z ) );
	var why = tool.RunPick( me, tool.PickMode, crate, crate.WorldTransform.ToLocal( new Transform( corner, Rotation.LookAt( Vector3.Backward ) ) ) );
	if ( why is not null ) problems.Add( why );
}
Pick( loose, bounds.Maxs.y );
Pick( fixedCrate, bounds.Mins.y );
return Done();
