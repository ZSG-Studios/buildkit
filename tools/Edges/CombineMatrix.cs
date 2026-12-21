// Independent bit masks for the six persisted modes, in wire format order.
var kinds = new CircuitType[] { CircuitType.Bool, CircuitType.Number, CircuitType.String, CircuitType.Vector,
	CircuitType.Angle, CircuitType.Entity, CircuitType.Array, CircuitType.Table };
var masks = new int[] { 7, 57, 1, 1, 1, 1, 1, 1 };
var modes = new int[] { -2147483647, -1, 0, 1, 2, 3, 4, 5, 6, 32, 2147483647 };
var checks = 0;
foreach ( var mode in modes )
{
	if ( CircuitCombine.Valid( mode, null ) ) return "FAIL null accepted " + mode;
	checks++;
}
for ( var flags = 0; flags < 4; flags++ )
{
	var input = flags < 2;
	var native = flags == 1 || flags == 3;
	var rebound = new CircuitPort( "A", CircuitType.Table, input, native );
	for ( var i = 0; i < kinds.Length; i++ )
	{
		for ( var step = 0; step < 3; step++ )
		{
			var port = step == 0 ? new CircuitPort( "A", kinds[i], input, native ) : rebound;
			if ( step != 0 ) port.Bind( kinds[i], step == 1 );
			var mirror = port.Native;
			var allowed = !input ? 0 : step == 1 ? 1 : masks[i];
			foreach ( var mode in modes )
			{
				var expected = mode >= 0 && mode < 6 && (allowed & (1 << mode)) != 0;
				if ( CircuitCombine.Valid( mode, port ) != expected || port.Auto != (step == 1) ||
					port.Type != kinds[i] || port.IsInput != input || port.Native != mirror )
					return $"FAIL type={i} flags={flags} step={step} mode={mode} expected={expected}";
				checks++;
			}
		}
	}
}

var owner = Connection.Local;
var scene = Game.ActiveScene;
var state = CircuitSystem.State();
var undo = state.UndoTokens;
if ( !Networking.IsHost || owner == null || Connection.All.Count() != 1 || scene.Name != "testing_scene" ||
	state.Stepping || undo.Count != 0 || undo.TrackedObjects != 0 || undo.DepartedCount != 0 ||
	scene.Children.Any( child => child.Tags.Has( "circuit_undo" ) && !child.IsDestroyed ) )
	return "FAIL requires isolated solo scene with empty undo lane";
var wires = CircuitLimits.Wires( owner );
var refused = 0;
var restored = 0;
// Siblings on one owned root isolate admission from the separate grouping budget.
var root = new GameObject( true, "bk_combine_matrix" );
try
{
	Ownable.Set( root, owner );
	for ( var mode = 1; mode <= 5; mode++ )
	{
		var parts = new List<CircuitComponent>();
		for ( var i = 0; i < 4; i++ )
		{
			var id = mode <= 2 ? "gate.not" : i == 3 ? "gate.add" : "input.constant";
			var go = new GameObject( root, true, "matrix_part" );
			var part = CircuitCatalog.Find( id ).Create( go );
			part.CatalogId = id;
			Ownable.Set( go, owner );
			parts.Add( part );
		}
		var target = parts[3];
		var group = 62500 + mode * 10;
		var seed = CircuitWiring.Link( new CircuitLinkRequest { Caller = owner, Source = parts[0],
			Output = "Out", Target = target, Input = "A", Group = group, Combine = 0 } );
		if ( !seed.Ok || target.Wires.Count != 1 ) return "FAIL seed " + mode + " " + seed.Reason;
		var first = target.Wires[0];
		var add = CircuitWiring.Link( new CircuitLinkRequest { Caller = owner, Source = parts[1],
			Output = "Out", Target = target, Input = "A", Group = group + 1, Combine = mode } );
		if ( !add.Ok || !add.Object.IsValid() || seed.Object == add.Object || target.Wires.Count != 2 ||
			target.Wires[0] != first || first.Combine != mode || target.Wires[1].Combine != mode )
			return "FAIL promotion " + mode + " " + add.Reason;
		var second = target.Wires[1];
		var rev = target.WireRevision;
		var count = undo.Count;
		foreach ( var other in modes )
		{
			var result = CircuitWiring.Link( new CircuitLinkRequest { Caller = owner,
				Source = other == mode ? parts[1] : parts[2], Output = "Out", Target = target,
				Input = "A", Group = group + 2, Combine = other } );
			var reason = other == 0 ? "circuit.refuse.multiple" :
				other == mode ? "circuit.refuse.duplicate_wire" : "circuit.refuse.combine";
			if ( result.Ok || result.Reason != reason || undo.Count != count || target.WireRevision != rev ||
				target.Wires.Count != 2 || target.Wires[0] != first || target.Wires[1] != second ||
				first.Combine != mode || second.Combine != mode || first.Source != parts[0] || second.Source != parts[1] )
				return $"FAIL mutation or wrong refusal {mode}/{other} {result.Reason}";
			refused++;
		}
		var evt = new UndoEvent { Client = owner, Objects = new List<GameObject> { add.Object } };
		if ( undo.Undone( evt ) != 1 || undo.Undone( evt ) != 0 || target.Wires.Count != 1 ||
			target.Wires[0] != first || first.Source != parts[0] || first.Combine != 0 || !first.IsLive )
			return "FAIL downgrade " + mode;
		restored++;
	}
}
finally
{
	if ( root.IsValid() ) root.DestroyImmediate();
	undo.Clear();
	CircuitSystem.Prune();
}
if ( root.IsValid() || undo.Count != 0 || undo.TrackedObjects != 0 || CircuitLimits.Wires( owner ) != wires ||
	checks != 1067 || refused != 55 || restored != 5 ) return "FAIL cleanup or incomplete matrix";
return $"PASS eligibility={checks} refusals={refused} promoted+restored={restored} repeatUndo=5 CLEAN";
