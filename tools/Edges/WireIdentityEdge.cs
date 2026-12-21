// Run once in Play. Inactive parts exercise saved wire data without joining the live graph.
var caller = Connection.Local;
var scene = Game.ActiveScene;
if ( !Game.IsPlaying || !Networking.IsHost || caller is null || Connection.All.Count() != 1 ||
	!scene.IsValid() || scene.Name != "testing_scene" ) return "FAIL WireIdentityEdge requires solo testing_scene";

GameObject root = null;
try
{
	root = new GameObject( false, "bk_wire_identity_edge" );
	var left = new GameObject( root, false, "edge_left" ).AddComponent<CircuitVectorSplitGate>();
	var right = new GameObject( root, false, "edge_right" ).AddComponent<CircuitVectorSplitGate>();
	var target = new GameObject( root, false, "edge_target" ).AddComponent<CircuitAddGate>();
	var chip = new GameObject( root, false, "edge_chip" ).AddComponent<CircuitChipComponent>();
	left.CatalogId = right.CatalogId = "gate.vector_split";
	target.CatalogId = "gate.add";
	chip.CatalogId = "chip";
	chip.Source = "@name North station\n@outputs A\nA = 1";
	var program = chip.Source;

	// Use the real registered entity methods without creating a machine or touching the global library.
	var table = new CircuitChipFunctions();
	CircuitChipEntityLib.Register( table );
	var empty = new CircuitChipType[0];
	var label = table.Find( CircuitChipType.Entity, "wireName", empty );
	var uuid = table.Find( CircuitChipType.Entity, "wireUUID", empty );
	var name = table.Find( CircuitChipType.Entity, "name", empty );
	if ( label is null || uuid is null || name is null ) return "FAIL missing Chip entity methods";
	var reads = 0;
	foreach ( var obj in new GameObject[] { null, root } )
	{
		var arguments = new object[] { obj };
		if ( (string)label.Run( null, arguments ) != "" || (string)uuid.Run( null, arguments ) != "" )
			return "FAIL missing or ordinary entity acquired Wire identity";
		reads += 2;
	}

	// Three incoming siblings and one fan-out sibling. Only one endpoint differs in each direction.
	var wires = new CircuitWire[] {
		new CircuitWire { Source = left, Output = "X", Input = "A", Format = 1, Combine = CircuitCombine.Sum },
		new CircuitWire { Source = left, Output = "Y", Input = "A", Format = 1, Combine = CircuitCombine.Sum },
		new CircuitWire { Source = right, Output = "X", Input = "A", Format = 1, Combine = CircuitCombine.Sum },
		new CircuitWire { Source = left, Output = "X", Input = "B", Format = 1 }
	};
	target.Wires.AddRange( wires );
	var initial = CircuitCableView.Snapshot( target );
	var ids = new HashSet<Guid>();
	var prefix = new string( 'a', 46 );
	var pair = "\ud83c\udf10";
	foreach ( var part in new CircuitComponent[] { left, right, target, chip } )
	{
		var go = part.GameObject;
		var original = go.Name;
		var id = go.Id;
		if ( id == Guid.Empty || !ids.Add( id ) ) return "FAIL duplicate or empty UUID";
		var arguments = new object[] { go };
		var values = new string[] { "  #North\n\t <gate>\u202e ", prefix + pair + "!", prefix + "b" + pair, "", "North gate" };
		var expected = new string[] { "North gate", prefix + pair, prefix + "b", "", "North gate" };
		for ( var i = 0; i < values.Length; ++i )
		{
			part.WireLabel = values[i];
			if ( part.WireLabel != expected[i] || part.WireUUID != id.ToString( "D" ) || go.Id != id ||
				(string)label.Run( null, arguments ) != expected[i] || (string)uuid.Run( null, arguments ) != part.WireUUID ||
				(string)name.Run( null, arguments ) != original || go.Name != original || chip.Source != program ||
				CircuitCableView.Snapshot( target ) != initial ) return $"FAIL {original} label case {i}";
			reads += 3;
		}
	}

	var unlink = CircuitHost.Hooks().UnlinkExact;
	if ( unlink is null ) return "FAIL missing exact unlink hook";
	var rejected = 0;
	var edits = 0;
	var stale = 0;
	for ( var i = 0; i < wires.Length; ++i )
	{
		var wire = wires[i];
		var source = (CircuitComponent)wire.Source;
		var before = CircuitCableView.Snapshot( target );
		var revision = target.WireRevision;
		var route = new CircuitRoute { Visible = true, Width = 0.2f + i * 0.1f };
		var selection = new CircuitRewireRequest { Caller = caller, OriginalSource = source, OriginalOutput = wire.Output,
			OriginalTarget = target, OriginalInput = wire.Input, Snapshot = before };
		if ( CircuitCableView.SetVisibility( target, "A", before, true ) ||
			CircuitCableView.SetRoute( target, "A", before, route ) ||
			CircuitCableView.SetVisibility( target, wire.Input, before, true, source, null ) ||
			CircuitCableView.SetVisibility( target, wire.Input, before, true, null, wire.Output ) ||
			CircuitCableView.SetRoute( target, wire.Input, before, route, right, "Y" ) ||
			CircuitCableView.SetVisibility( target, wire.Input, before, true, source, "Z" ) ||
			target.WireRevision != revision ) return $"FAIL ambiguous or missing selection {i}";
		rejected += 6;
		if ( !CircuitCableView.SetRoute( target, wire.Input, before, route, source, wire.Output ) ||
			wire.Route == route || wire.Route is null || wire.Route.Width != route.Width || !wire.Route.Visible ||
			target.WireRevision != revision + 1 ) return $"FAIL exact route {i}";
		var installed = wire.Route;
		var current = CircuitCableView.Snapshot( target );
		if ( CircuitCableView.SetVisibility( target, wire.Input, before, false, source, wire.Output ) ||
			CircuitCableView.SetRoute( target, wire.Input, before, route, source, wire.Output ) ||
			unlink( selection ) != "circuit.refuse.stale_preview" || !installed.Visible ||
			CircuitCableView.Snapshot( target ) != current ) return $"FAIL stale selection {i}";
		stale += 3;
		if ( !CircuitCableView.SetVisibility( target, wire.Input, current, false, source, wire.Output ) ||
			wire.Route != installed || installed.Visible || target.WireRevision != revision + 2 ||
			target.Wires.Count != wires.Length ) return $"FAIL exact visibility {i}";
		edits += 2;
		for ( var j = 0; j < wires.Length; ++j )
		{
			var other = wires[j];
			if ( target.Wires[j] != other || (j > i && other.Route is not null) ||
				(j <= i && (other.Route is null || other.Route.Visible || other.Route.Width != 0.2f + j * 0.1f)) )
				return $"FAIL edit {i} changed sibling {j}";
		}
	}

	// A replacement can have identical endpoint text. Its revision must invalidate the old selection.
	var old = CircuitCableView.Snapshot( target );
	var replacement = new CircuitWire { Source = left, Output = "X", Input = "A", Format = 1, Combine = CircuitCombine.Sum };
	target.Wires[0] = replacement;
	target.WireRevision++;
	if ( CircuitCableView.SetVisibility( target, "A", old, true, left, "X" ) || replacement.Route is not null )
		return "FAIL stale selection reached same-endpoint replacement";
	stale++;
	target.Wires.Add( wires[0] );
	target.WireRevision++;
	var duplicate = CircuitCableView.Snapshot( target );
	if ( CircuitCableView.SetVisibility( target, "A", duplicate, true, left, "X" ) ||
		unlink( new CircuitRewireRequest { Caller = caller, OriginalTarget = target, OriginalInput = "A",
			OriginalSource = left, OriginalOutput = "X", Snapshot = duplicate } ) != "circuit.refuse.stale_preview" ||
		CircuitCableView.Snapshot( target ) != duplicate || replacement.Route is not null || wires[0].Route.Visible )
		return "FAIL duplicate exact identity accepted";
	rejected += 2;
	return $"PASS UUIDs={ids.Count} ChipReads={reads} exactEdits={edits} ambiguousOrMissing={rejected} stale={stale} program=intact";
}
catch ( Exception error ) { return "FAIL WireIdentityEdge " + error.Message; }
finally
{
	if ( root.IsValid() ) root.DestroyImmediate();
}
