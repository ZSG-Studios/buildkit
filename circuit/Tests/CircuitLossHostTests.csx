/// <summary>Host loss receipts enumerate the authorized graph independent of capped WireEnds.</summary>
public static class CircuitLossHostTests
{
	const string Review = "circuit.refuse.confirm_change";

	public static string Run()
	{
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null || !caller.IsHost || Connection.All.Count() != 1 )
			return "requires disposable solo host";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var rate = CircuitLimits.Spawns();
		rate.Clear();
		try
		{
			CheckNative( check, rig, caller );
			var subject = Part( rig, caller, "gate.and" );
			var empty = Edit( caller, subject );
			check.Equal( Review, CircuitEdit.Apply( empty ), "zero-link edit asks for confirmation" );
			check.Equal( "", empty.LossRows, "verified zero is an empty receipt" );
			CheckFanout( check, rig, caller, subject );
			CheckQuota( check, caller, subject );
		}
		finally
		{
			CircuitNativeResetPreview.Cancel( caller );
			rate.Clear();
			rig.Dispose();
		}
		return check.Result();
	}

	static CircuitComponent Part( CircuitTestRig rig, Connection caller, string id )
	{
		var part = rig.Spawn( id );
		Ownable.Set( part.GameObject, caller );
		return part;
	}

	static CircuitEditRequest Edit( Connection caller, CircuitComponent subject )
		=> new CircuitEditRequest { Caller = caller, Target = subject, Entry = "gate.or", Scale = 1,
			Hooks = new CircuitPlaceHooks { Apply = (target, settings) => { } } };

	static string Row( Component source, string from, string output, Component target, string to, string input )
		=> $"{from} [{source.GameObject.Id}].{output} → {to} [{target.GameObject.Id}].{input}";

	static void Rows( CircuitCheck check, CircuitEditRequest edit, List<string> expected, string context )
	{
		check.Equal( Review, CircuitEdit.Apply( edit ), context + " asks for confirmation" );
		if ( edit.LossRows is null )
		{
			check.True( false, context + " receipt missing" );
			return;
		}
		var rows = edit.LossRows.Split( '\n' );
		check.Equal( expected.Count, rows.Length, context + " exact row count" );
		var distinct = new HashSet<string>( rows );
		check.True( distinct.Count == rows.Length && expected.All( row => distinct.Contains( row ) ),
			context + " exact authorized rows" );
	}

	// Load the same live data records as a saved circuit. Independent roots avoid
	// hitting the separate native-contraption traversal limit before the row cap.
	static CircuitWire Data( CircuitComponent from, CircuitComponent to, string input )
	{
		var wire = new CircuitWire { Source = from, Output = "Out", Input = input, Format = 1 };
		to.Wires.Add( wire );
		CircuitSystem.Listen( from, to );
		CircuitSystem.Recount( to );
		return wire;
	}

	static ManualLink Pair( Component source, string output, Component target, string input )
	{
		var a = new GameObject( source.GameObject, true, "link" ).AddComponent<ManualLink>();
		var b = new GameObject( target.GameObject, true, "link" ).AddComponent<ManualLink>();
		a.Body = b.GameObject;
		b.Body = a.GameObject;
		foreach ( var end in new[] { a, b } )
		{
			end.SignalSource = source;
			end.SignalOutputId = output;
			end.SignalTarget = target;
			end.SignalInputId = input;
		}
		return a;
	}

	static void CheckNative( CircuitCheck check, CircuitTestRig rig, Connection caller )
	{
		var gate = (CircuitAndGate)Part( rig, caller, "gate.and" );
		var board = rig.Object( "private fixture button name" );
		Ownable.Set( board, caller );
		var button = board.AddComponent<ButtonEntity>();
		var incoming = Pair( button, "Pressed", gate, "B" );
		button.Pressed.Connections.Add( new SignalConnection { Target = gate, Input = "B" } );
		check.True( string.IsNullOrEmpty( gate.WireEnds ), "native-only fixture has no data WireEnds" );
		var expected = new List<string> { "* " + Row( button, "Button", "Pressed", gate, "gate.and", "B" ) };
		Rows( check, Edit( caller, gate ), expected, "native-only" );

		var sink = rig.Object( "private fixture light name" );
		Ownable.Set( sink, caller );
		var light = sink.AddComponent<PointLightEntity>();
		var outgoing = Pair( gate, "Out", light, "On" );
		gate.Out.Connections.Add( new SignalConnection { Target = light, Input = "On" } );
		var source = Part( rig, caller, "gate.not" );
		var data = Data( source, gate, "A" );
		expected.Add( "* " + Row( gate, "gate.and", "Out", light, "PointLight", "On" ) );
		expected.Add( Row( source, "gate.not", "Out", gate, "gate.and", "A" ) );
		Rows( check, Edit( caller, gate ), expected, "mixed native and data" );
		check.True( incoming.IsValid() && incoming.Body.IsValid() && outgoing.IsValid() && outgoing.Body.IsValid() &&
			button.Pressed.Connections.Count == 1 && gate.Out.Connections.Count == 1 && gate.WireInto( "A" ) == data,
			"preview leaves both native pairs and the data wire intact" );
	}

	static void CheckFanout( CircuitCheck check, CircuitTestRig rig, Connection caller, CircuitComponent subject )
	{
		var sinks = new List<CircuitComponent>();
		var expected = new List<string>();
		for ( var i = 0; i < 66; i++ )
		{
			var sink = Part( rig, caller, "gate.not" );
			sinks.Add( sink );
			Data( subject, sink, "A" );
			expected.Add( Row( subject, "gate.and", "Out", sink, "gate.not", "A" ) );
		}
		var capped = subject.WireEnds;
		var summary = new List<CircuitWireEnd>();
		CircuitWireEnds.Parse( capped, false, summary );
		check.Equal( 64, summary.Count, "replicated outgoing summary stays capped" );
		var edit = Edit( caller, subject );
		Rows( check, edit, expected, "66 real outgoing wires" );
		CheckStale( check, subject, sinks, edit, capped );

		var loop = Data( subject, subject, "A" );
		expected.Add( Row( subject, "gate.and", "Out", subject, "gate.and", "A" ) );
		for ( var i = expected.Count; i < 128; i++ )
		{
			var sink = Part( rig, caller, "gate.not" );
			sinks.Add( sink );
			Data( subject, sink, "A" );
			expected.Add( Row( subject, "gate.and", "Out", sink, "gate.not", "A" ) );
		}
		Rows( check, Edit( caller, subject ), expected, "128 rows including one self-loop" );
		var last = Part( rig, caller, "gate.not" );
		var lastWire = Data( subject, last, "A" );
		var overflow = Edit( caller, subject );
		overflow.Confirmed = true;
		check.Equal( "circuit.refuse.preview_limit", CircuitEdit.Apply( overflow ), "129th row refuses confirmation" );
		check.Equal( null, overflow.LossRows, "capacity refusal publishes no partial rows" );
		check.True( subject.Active && subject.WireInto( "A" ) == loop && last.WireInto( "A" ) == lastWire &&
			sinks.All( x => x.WireInto( "A" )?.Source == subject ), "capacity refusal leaves every wire live" );
	}

	static void CheckStale( CircuitCheck check, CircuitComponent subject, List<CircuitComponent> sinks,
		CircuitEditRequest edit, string capped )
	{
		var unlisted = sinks.FirstOrDefault( x => capped is not null && !capped.Contains( x.GameObject.Id.ToString() ) );
		if ( !unlisted.IsValid() )
		{
			check.True( false, "no unlisted wire in fanout fixture" );
			return;
		}
		var old = unlisted.WireInto( "A" );
		var shown = edit.LossRows;
		unlisted.Wires.Remove( old );
		var replacement = Data( subject, unlisted, "A" );
		check.True( replacement.ResetId != old.ResetId && subject.WireEnds == capped,
			"replacement beyond the cap leaves the replicated summary identical" );
		edit.Confirmed = true;
		check.Equal( Review, CircuitEdit.Apply( edit ), "stale confirmation rejects replacement with identical endpoints" );
		check.Equal( shown, edit.LossRows, "endpoint receipt is identical despite changed host wire identity" );
		check.True( subject.Active && unlisted.WireInto( "A" ) == replacement &&
			sinks.All( x => x.WireInto( "A" )?.Source == subject ), "stale confirmation leaves all wires live" );
	}

	static void CheckQuota( CircuitCheck check, Connection caller, CircuitComponent subject )
	{
		var rate = CircuitLimits.Spawns();
		var limit = CircuitPolicy.Current().SpawnsPerSecond;
		check.True( limit > 0 && rate.Count( caller.Id ) > 0, "previews use the existing edit window" );
		if ( limit <= 0 ) return;
		for ( var i = rate.Count( caller.Id ); i < limit; i++ )
			check.Equal( null, CircuitLimits.CheckEdit( caller ), "fill existing edit window" );
		var refused = Edit( caller, subject );
		check.Equal( "circuit.refuse.too_fast", CircuitEdit.Apply( refused ), "exhausted quota rejects preview" );
		check.Equal( null, refused.LossRows, "quota refusal publishes no rows" );
		check.Equal( limit, rate.Count( caller.Id ), "quota refusal does not extend the existing window" );
	}
}
