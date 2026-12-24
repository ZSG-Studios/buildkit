// Align's gallery: a small dining room. __SHOT__ is lines (before and after in one scene) or turn.
var shot = "__SHOT__";
Box( "floor", new Vector3( 210, -20, 1 ), new Vector3( 260, 320, 2 ), new Color( 0.45f, 0.29f, 0.17f ) );
Box( "wall", new Vector3( 343, -20, 72 ), new Vector3( 6, 320, 144 ), new Color( 0.55f, 0.66f, 0.62f ) );
Box( "skirting", new Vector3( 339, -20, 7 ), new Vector3( 2, 320, 10 ), new Color( 0.92f, 0.9f, 0.84f ) );
var tool = HeldTool() as AlignTool;
if ( tool is null ) return "FAILED Align is not out";
tool.Constructs.Clear();
tool.SourceSlot = tool.TargetSlot = 0;
// The whole set is built in one frame, so the per-frame limits are off until Play stops.
AlignServerHost.Policy().RequestsMsPerTick = 0;
AlignServerHost.Policy().MaxRequestsPerTickTotal = 0;

void Pick( AlignPickMode mode, GameObject go, Vector3 at, Vector3 normal )
{
	tool.PickMode = mode;
	var rot = Rotation.LookAt( normal, MathF.Abs( normal.z ) > 0.5f ? Vector3.Forward : Vector3.Up );
	var why = tool.RunPick( me, mode, go, go.WorldTransform.ToLocal( new Transform( at, rot ) ) );
	if ( why is not null ) problems.Add( "pick: " + why );
}
void Act( AlignActionMode mode, GameObject target, float angle = 90 )
{
	tool.Action = mode;
	var why = tool.RunAction( me, new AlignActionRequest { Mode = mode, Target = target, Eye = player.EyeTransform.Position,
		Constructs = tool.Constructs, RotateAngle = angle, MoveOntoLine = false } );
	if ( why is not null ) problems.Add( mode + ": " + why );
}

if ( shot == "lines" )
{
	// Two benches at a long table, one pushed crooked. A line along each, then the crooked one is turned to match.
	var table = "models/sbox/home/cafeteria_table/cafeteria_table.vmdl";
	var bench = "models/sbox/home/cafeteria_bench/cafeteria_bench.vmdl";
	var long_ = Model.Load( bench ).Bounds;
	var alongX = long_.Size.x >= long_.Size.y;
	var yaw = alongX ? 90f : 0f;
	Stand( table, 205, 5, yaw, 2 );
	var straight = Stand( bench, 242, 5, yaw, 2 );
	var crooked = Stand( bench, 160, 5, yaw + 32, 2 );
	void Line( GameObject go )
	{
		var mid = long_.Center.WithZ( long_.Maxs.z );
		var half = alongX ? new Vector3( long_.Size.x * 0.45f, 0, 0 ) : new Vector3( 0, long_.Size.y * 0.45f, 0 );
		Pick( AlignPickMode.LineTwoPoints, go, go.WorldTransform.PointToWorld( mid - half ), Vector3.Up );
		Pick( AlignPickMode.LineTwoPoints, go, go.WorldTransform.PointToWorld( mid + half ), Vector3.Up );
	}
	Line( crooked );
	Line( straight );
	tool.Action = AlignActionMode.AlignLines;
	tool.MoveOntoLine = false;
	tool.ReverseLine = false;
	Look( Vector3.Zero, new Vector3( 195, -45, 10 ) );
	return Done();
}

// A chair is turned about a line through the middle of the table: a quarter, half and three quarters of the way round.
var top = "models/sbox/home/wooden_table_01/wooden_table_01.vmdl";
var chair = "models/sbox/home/wooden_chair/wooden_chair.vmdl";
var middle = new Vector3( 200, 5, 0 );
var dining = Stand( top, middle.x, middle.y, 0, 2 );
var height = Model.Load( top ).Bounds.Size.z + 2;
var reach = Model.Load( top ).Bounds.Size.x * 0.5f + 20;
var chairs = new List<GameObject>();
for ( var i = 0; i < 4; i++ ) chairs.Add( Stand( chair, middle.x - reach, middle.y, -90, 2 ) );
Pick( AlignPickMode.LineHitNormal, dining, middle.WithZ( height ), Vector3.Up );
tool.RotateAngle = 90;
for ( var i = 1; i < 4; i++ ) Act( AlignActionMode.RotateAroundLine, chairs[i], i == 3 ? -90 : i * 90 );
tool.Action = AlignActionMode.RotateAroundLine;
Look( Vector3.Zero, new Vector3( 195, -45, 10 ) );
return Done();
