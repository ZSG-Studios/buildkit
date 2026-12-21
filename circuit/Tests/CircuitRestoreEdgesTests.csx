/// <summary>Saved Reset readiness is restricted to restored edges. Ordinary live signals stay immediate.</summary>
public static class CircuitRestoreEdgesTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Available( check, rig, false );
			Available( check, rig, true );
			Interrupted( check, rig, "gate" );
			Interrupted( check, rig, "source" );
			Interrupted( check, rig, "replace" );
			Native( check, rig );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static CircuitConstant Source( CircuitTestRig rig, bool active, float value )
	{
		var root = rig.Keep( new GameObject( false, "circuit_restore_edges_source" ) );
		var part = root.AddComponent<CircuitConstant>();
		part.CatalogId = "input.constant";
		part.CircuitFormat = 2;
		part.Value = value;
		if ( active ) root.Enabled = true;
		CircuitSystem.Step( 0 );
		return part;
	}

	static void Drive( CircuitConstant part, float value )
	{
		CircuitSystem.Step( 0 );
		part.Value = value;
		CircuitSystem.Step( 0 );
	}

	static void Pair( CircuitCheck check, CircuitToggleGate flip, CircuitCounterGate count,
		bool clock, bool reset, bool on, double total, string phase )
	{
		check.True( flip.In == clock && count.Increment == clock && !count.Decrement &&
			flip.Reset == reset && count.Reset == reset, phase + " input levels" );
		check.Equal( on, CircuitTestRig.Bool( flip ), phase + " Toggle" );
		check.Equal( total, CircuitTestRig.Number( count, "Count" ), phase + " Counter" );
	}

	static void Available( CircuitCheck check, CircuitTestRig rig, bool disabled )
	{
		var label = disabled ? "disabled Reset" : "missing Reset";
		var clock = Source( rig, true, 1 );
		var reset = disabled ? Source( rig, false, 1 ) : null;
		var flip = (CircuitToggleGate)Attach( rig, false, clock, reset, false );
		var count = (CircuitCounterGate)Attach( rig, true, clock, reset, false );
		Pair( check, flip, count, true, false, true, 2.5, label + " does not postpone first edge" );
		flip.Enabled = false;
		count.Enabled = false;
		flip.Enabled = true;
		count.Enabled = true;
		CircuitSystem.Step( 0 );
		Pair( check, flip, count, true, false, true, 2.5, label + " held across re-enable" );
		if ( disabled )
		{
			check.True( !reset.Active && flip.WireInto( "Reset" )?.Source == reset &&
				count.WireInto( "Reset" )?.Source == reset, "inactive Reset is still wired to both" );
			reset.GameObject.Enabled = true;
			CircuitSystem.Step( 0 );
			Pair( check, flip, count, true, true, false, 0, "late live Reset clears both" );
			Drive( reset, 0 );
			Pair( check, flip, count, true, false, false, 0, "live Reset release consumes held edges" );
		}
		else check.True( flip.WireInto( "Reset" ) is null && count.WireInto( "Reset" ) is null, "no Reset wire" );
		Drive( clock, 0 );
		Drive( clock, 1 );
		Pair( check, flip, count, true, false, disabled, disabled ? 2.5 : 5.0, label + " fresh edge" );
	}

	static CircuitComponent Attach( CircuitTestRig rig, bool counter, CircuitConstant clock,
		CircuitConstant reset, bool restoredReset )
	{
		var root = rig.Keep( new GameObject( false, "circuit_restore_edges_gate" ) );
		var id = counter ? "gate.counter" : "gate.toggle";
		var part = CircuitCatalog.Find( id ).Create( root );
		part.CatalogId = id;
		part.CircuitFormat = 2;
		part.Wires.Add( new CircuitWire { Input = counter ? "Increment" : "In", Source = clock, Output = "Out", Format = 1 } );
		if ( reset is not null )
			part.Wires.Add( new CircuitWire { Input = "Reset", Source = reset, Output = "Out", Format = 1 } );

		// Bit 1 is the rising input. Only a Reset active at copy time carries bit 4.
		int mask = restoredReset ? 5 : 1;
		if ( counter )
		{
			var gate = (CircuitCounterGate)part;
			gate.Step = 2.5f;
			gate.ActiveInputs = mask;
		}
		else ((CircuitToggleGate)part).ActiveInputs = mask;
		root.Enabled = true;
		CircuitSystem.Step( 0 );
		return part;
	}

	static void Interrupted( CircuitCheck check, CircuitTestRig rig, string kind )
	{
		var clock = Source( rig, true, 1 );
		var reset = Source( rig, false, 0 );
		var flip = (CircuitToggleGate)Attach( rig, false, clock, reset, true );
		var count = (CircuitCounterGate)Attach( rig, true, clock, reset, true );
		var first = flip.WireInto( "Reset" );
		var second = count.WireInto( "Reset" );
		check.True( !reset.Active && first?.Source == reset && second?.Source == reset, kind + " pending Reset wires" );
		Pair( check, flip, count, true, false, false, 0, kind + " waits for initial Reset" );

		if ( kind == "gate" )
		{
			flip.Enabled = false;
			count.Enabled = false;
			reset.GameObject.Enabled = true;
			CircuitSystem.Step( 0 );
			flip.Enabled = true;
			count.Enabled = true;
		}
		else if ( kind == "source" )
		{
			// Match the BN latch control. Interrupt a real queued source before its first receipt.
			var policy = CircuitPolicy.Current();
			var work = policy.MaxWorkPerTick;
			try
			{
				policy.MaxWorkPerTick = 0;
				reset.GameObject.Enabled = true;
				check.True( reset.Active && CircuitSystem.State().Queued.Contains( reset ), "Reset queued before detach" );
				reset.Enabled = false;
				check.True( !CircuitSystem.State().Live.Contains( reset ), "queued Reset detached" );
			}
			finally { policy.MaxWorkPerTick = work; }
			CircuitSystem.Step( 0 );
			reset.Enabled = true;
		}
		else
		{
			var next = Source( rig, true, 0 );
			check.Equal( null, rig.Wire( next, "Out", flip, "Reset" ), "replace pending Toggle Reset" );
			check.Equal( null, rig.Wire( next, "Out", count, "Reset" ), "replace pending Counter Reset" );
			check.True( flip.WireInto( "Reset" ) != first && count.WireInto( "Reset" ) != second &&
				flip.WireInto( "Reset" )?.Source == next && count.WireInto( "Reset" )?.Source == next,
				"both new Reset wires replace the original identities" );
			reset.GameObject.Enabled = true;
			Drive( reset, 1 );
			reset = next;
		}

		CircuitSystem.Step( 0 );
		check.True( reset.Active && flip.WireInto( "Reset" )?.Source == reset && count.WireInto( "Reset" )?.Source == reset,
			kind + " restored live Reset source" );
		Pair( check, flip, count, true, false, false, 0, kind + " consumed held edges" );
		Drive( clock, 0 );
		Drive( clock, 1 );
		Pair( check, flip, count, true, false, true, 2.5, kind + " accepts fresh edges" );
		Drive( reset, 1 );
		Pair( check, flip, count, true, true, false, 0, kind + " current Reset remains live" );
	}

	static void Native( CircuitCheck check, CircuitTestRig rig )
	{
		var flip = (CircuitToggleGate)rig.Spawn( "gate.toggle" );
		var count = (CircuitCounterGate)rig.Spawn( "gate.counter" );
		count.Step = 2.5f;
		var clock = (CircuitNotGate)rig.Spawn( "gate.not" );
		var reset = (CircuitNotGate)rig.Spawn( "gate.not" );
		rig.Feed( clock, "A", true );
		rig.Feed( reset, "A", true );
		clock.Out.Connections.Add( new SignalConnection { Target = flip, Input = "In" } );
		clock.Out.Connections.Add( new SignalConnection { Target = count, Input = "Increment" } );
		reset.Out.Connections.Add( new SignalConnection { Target = flip, Input = "Reset" } );
		reset.Out.Connections.Add( new SignalConnection { Target = count, Input = "Reset" } );
		check.True( flip.Wires.Count == 0 && count.Wires.Count == 0, "native controls use no Circuit wires" );
		rig.Feed( clock, "A", false );
		Pair( check, flip, count, true, false, true, 2.5, "live native rising edge" );
		rig.Feed( reset, "A", false );
		Pair( check, flip, count, true, true, false, 0, "native Reset priority" );
		rig.Feed( reset, "A", true );
		Pair( check, flip, count, true, false, false, 0, "native release cannot replay" );
		rig.Feed( clock, "A", true );
		rig.Feed( clock, "A", false );
		Pair( check, flip, count, true, false, true, 2.5, "fresh native edge" );
	}
}
