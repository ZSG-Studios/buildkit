var scene = Game.ActiveScene;
var caller = Connection.Local;
var state = CircuitSystem.State();
var undo = state.UndoTokens;
if ( !Game.IsPlaying || !Networking.IsHost || caller == null || Connection.All.Count() != 1 ||
	!scene.IsValid() || scene.Name != "testing_scene" || state.Stepping || state.Flushing ||
	state.Live.Count != 0 || undo.Count != 0 || undo.TrackedObjects != 0 || undo.CountOf( caller.Id ) != 0 ||
	state.GroupQueue.Count != 0 || state.GroupQueued.Count != 0 )
	return "FAIL WireUndoEdge requires idle solo testing_scene";
var priorRoot = scene.Children.FirstOrDefault( x => x.IsValid() && !x.IsDestroyed && x.Tags.Has( "circuit_undo" ) );
var wiresBefore = CircuitLimits.Wires( caller );
var result = "";
GameObject holder = null;
GameObject tokenRoot = null;
var tokens = new List<GameObject>();
try
{
	// One hierarchy avoids creating or spending a grouping pair. Keep all device identities distinct.
	holder = new GameObject( false, "bk_gs_wire_undo" );
	Ownable.Set( holder, caller );
	var parts = new List<CircuitComponent>();
	for ( var i = 0; i < 5; i++ )
	{
		var go = new GameObject( holder, true, "bk_gs_wire_" + i );
		var id = i < 3 ? "input.constant" : "gate.add";
		var part = CircuitCatalog.Find( id ).Create( go );
		part.CatalogId = id;
		if ( part is CircuitConstant number ) number.Value = i == 0 ? 2 : i == 1 ? 5 : 11;
		parts.Add( part );
	}
	holder.Enabled = true;
	foreach ( var part in parts )
		if ( !part.Active || part.GameObject.Root != holder || part.Owner != caller )
			return "FAIL unexpected hierarchy or owner";
	var target = parts[3];
	var control = parts[4];
	var sources = new int[] { 0, 0, 1, 2, 2, 2, 1, 2 };
	var groups = new int[] { 0, 0, 1, 2, 1, 3, 4, 4 };
	var records = new List<CircuitWire>();
	string oldSnapshot = null;
	string oldEnds = null;
	int oldRevision = 0;
	for ( var i = 0; i < sources.Length; i++ )
	{
		var to = i == 1 || i >= 6 ? control : target;
		// Put B last before replacing it so the endpoint text is byte-for-byte unchanged.
		var input = i == 4 || i == 5 ? "B" : "A";
		var mode = i == 2 || i == 3 || i >= 6 ? CircuitCombine.Sum : CircuitCombine.Single;
		var linked = CircuitWiring.Link( new CircuitLinkRequest { Caller = caller, Source = parts[sources[i]],
			Output = "Out", Target = to, Input = input, Combine = mode, Group = 73920 + groups[i] } );
		if ( !linked.Ok || !linked.Object.IsValid() ) return "FAIL link " + i + " " + linked.Reason;
		if ( !tokens.Contains( linked.Object ) ) tokens.Add( linked.Object );
		tokenRoot = linked.Object.Parent;
		if ( tokens.IndexOf( linked.Object ) != groups[i] ) return "FAIL click group " + i;
		records.Add( to.Wires.Last() );
		if ( i == 4 )
		{
			oldSnapshot = CircuitCableView.Snapshot( target );
			oldEnds = target.WireEnds;
			oldRevision = target.WireRevision;
		}
	}
	var current = CircuitCableView.Snapshot( target );
	if ( target.WireRevision == oldRevision || target.WireEnds != oldEnds || current == oldSnapshot ||
		records[4] == records[5] || target.WireInto( "B" ) != records[5] || target.Input( "A" ).Number != 18 ||
		control.Input( "A" ).Number != 18 || target.Wires.Count != 4 || control.Wires.Count != 3 )
		return "FAIL same-endpoint replacement or initial totals";
	var stale = new CircuitRewireRequest { Caller = caller, OriginalSource = parts[2], OriginalOutput = "Out",
		OriginalTarget = target, OriginalInput = "B", Snapshot = oldSnapshot, Source = parts[2], Output = "Out",
		Target = target, Input = "B", Shape = "", Path = new CircuitRoute { Paint = 4 }, Group = 73925 };
	if ( CircuitWiring.UnlinkExact( stale ) != "circuit.refuse.stale_preview" ||
		CircuitWiring.Rewire( stale ).Reason != "circuit.refuse.stale_preview" ||
		current != CircuitCableView.Snapshot( target ) || target.WireInto( "B" ) != records[5] || undo.Count != 5 )
		return "FAIL stale revision accepted or changed state";
	var mixed = new UndoEvent { Client = caller, Objects = new List<GameObject> { tokens[1] } };
	if ( undo.Undone( mixed ) != 1 || target.Wires.Count != 3 || target.Wires.Contains( records[2] ) ||
		!target.Wires.Contains( records[0] ) || !target.Wires.Contains( records[3] ) || target.WireInto( "B" ) != records[5] ||
		records[0].Combine != CircuitCombine.Sum || records[3].Combine != CircuitCombine.Sum ||
		target.Input( "A" ).Number != 13 || target.Input( "B" ).Number != 11 )
		return "FAIL old group touched later sibling or replacement";
	var after = CircuitCableView.Snapshot( target );
	var together = new UndoEvent { Client = caller, Objects = new List<GameObject> { tokens[4] } };
	if ( undo.Undone( together ) != 2 || control.Wires.Count != 1 || control.WireInto( "A" ) != records[1] ||
		records[1].Combine != CircuitCombine.Single || control.Input( "A" ).Number != 2 )
		return "FAIL grouped removal did not restore original single";
	var restored = CircuitCableView.Snapshot( control );
	if ( undo.Undone( mixed ) != 0 || undo.Undone( together ) != 0 || after != CircuitCableView.Snapshot( target ) ||
		restored != CircuitCableView.Snapshot( control ) || CircuitLimits.Wires( caller ) != wiresBefore + 4 )
		return "FAIL repeated undo mutated survivors or counts";
	result = "PASS links=8 tokens=5 staleRefusals=2 groupedRemoved=1+2 replay=0 survivors=4 Sum=13 B=11 Single=2";
}
finally
{
	if ( holder.IsValid() ) holder.DestroyImmediate();
	// Empty index at entry. Retire only our tokens in creation order so the FIFO unlists its head.
	for ( var i = 0; i <= 5; i++ )
	{
		var token = undo.TokenFor( caller.Id, 73920 + i );
		if ( token.IsValid() && !tokens.Contains( token.GameObject ) ) tokens.Add( token.GameObject );
	}
	foreach ( var go in tokens )
		if ( go.IsValid() && !go.IsDestroyed ) go.DestroyImmediate();
	if ( priorRoot is null && tokenRoot.IsValid() && !tokenRoot.Children.Any() && tokenRoot.Tags.Has( "circuit_undo" ) )
		tokenRoot.DestroyImmediate();
}
if ( holder.IsValid() || state.Live.Count != 0 || undo.Count != 0 || undo.TrackedObjects != 0 ||
	undo.CountOf( caller.Id ) != 0 || CircuitLimits.Wires( caller ) != wiresBefore ||
	state.GroupQueue.Count != 0 || state.GroupQueued.Count != 0 ||
	(priorRoot is null ? tokenRoot.IsValid() : tokenRoot != priorRoot || !priorRoot.IsValid()) )
	return "FAIL WireUndoEdge cleanup";
return result + " cleanup=clean";
