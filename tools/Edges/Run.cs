// Editor body. Each fixture runs in the mounted script environment.
var scene = Game.ActiveScene;
var owner = Connection.Local;
var rows = new List<string>();
void Confirm()
{
	cancellationToken.ThrowIfCancellationRequested();
	if ( System.Environment.ProcessId != __PID__ || !Game.IsEditor || !Game.IsPlaying ||
		!scene.IsValid() || Game.ActiveScene != scene || scene.Name != "testing_scene" ||
		!Networking.IsHost || owner == null || Connection.Local != owner || Connection.All.Count() != 1 )
		throw new InvalidOperationException( "Expected the original solo Buildkit Play scene." );
}

async System.Threading.Tasks.Task Settle()
{
	Confirm();
	for ( var i = 0; i < 3; ++i )
	{
		var frame = Game.Scripting.Run<System.Threading.Tasks.Task<int>>(
			"return Game.ActiveScene.GetAllComponents<BuildkitPlayMeter>().Single().NextFrame();" );
		await frame.WaitAsync( System.TimeSpan.FromSeconds( 2 ), cancellationToken );
		Confirm();
	}
}

void CheckCleanup()
{
	var remaining = scene.GetAllObjects( false ).Where( x => x.Name != null &&
		(x.Name.StartsWith( "sg_probe_group_" ) || x.Name.StartsWith( "bk_sg_owner_identity_" ) ||
		x.Name.StartsWith( "bk_lens_edge_" ) || x.Name.StartsWith( "bk_ghost_" ) || x.Name.StartsWith( "bk_gs_bulk_edge_" ) || x.Name == "bk_sg_chip_edges") ).Select( x => x.Name ).ToArray();
	if ( remaining.Length != 0 ) throw new Exception( "Remaining fixtures: " + string.Join( ", ", remaining ) );
	if ( !Game.Scripting.Run<bool>( "var s = CircuitSystem.State(); return s.GroupQueue.Count == 0 && s.GroupQueued.Count == 0;" ) )
		throw new Exception( "Circuit grouping lane still has pending work." );
}

Confirm();
CheckCleanup();
// No parts exist on the empty test map. Start the normal fixed-update runner before
// asking for a fresh grouping window, including after another suite spent the last one.
if ( !Game.Scripting.Run<bool>( "return CircuitTickRunner.Ensure( Game.ActiveScene ).IsValid();" ) )
	throw new Exception( "Missing Circuit fixed-update runner." );
await Settle();
foreach ( var name in new[] { "GroupEdge", "SafeguardOwnerIdentity", "ChipEdges", "BlueprintPartialStop", "StackAlignEdge",
	"CombineMatrix", "DoorInputs", "WireUndoEdge", "WireDeliveryEdge", "WireIdentityEdge", "WireDisplayEdge", "BlueprintCombineEdge", "TabletEdge", "GameGrantEdge", "BulkRemovalEdge", "LensEdge", "GhostHeldEdge" } )
{
	var body = System.IO.File.ReadAllText( System.IO.Path.Combine( @"__FOLDER__", name + ".cs" ) );
	if ( string.IsNullOrWhiteSpace( body ) ) throw new Exception( name + " is empty" );
	for ( var i = 0; i < (name == "GroupEdge" ? 7 : 1); ++i )
	{
		Confirm();
		if ( name == "GroupEdge" )
		{
			// Wait for admission before invoking a case. Never retry a failed or skipped case.
			for ( var n = 0; n < 30; ++n )
			{
				if ( Game.Scripting.Run<bool>( "var s = CircuitSystem.State(); return !s.Stepping && s.Grouping.Has() && s.GroupChecks == 0;" ) ) break;
				await Settle();
			}
		}
		string result;
		try { result = Game.Scripting.Run<string>( body.Replace( "__MODE__", i.ToString() ) ); }
		catch ( Exception ex ) { result = "FAIL " + ex.Message; }
		await Settle();
		CheckCleanup();
		var expected = name == "GroupEdge" ? $"PASS mode={i} drained=1 stock=intact " : "PASS ";
		if ( string.IsNullOrWhiteSpace( result ) || !result.StartsWith( expected, StringComparison.Ordinal ) ||
			(name == "StackAlignEdge" && !result.EndsWith( " CLEAN" )) ||
			(name == "BlueprintPartialStop" && !result.EndsWith( " clean=True" )) )
			result = $"FAIL case {i} failed or skipped: {result ?? "(null)"}";
		rows.Add( name + " " + result );
	}
}
return new { rows };
