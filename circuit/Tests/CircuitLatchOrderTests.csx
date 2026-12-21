/// <summary>Exercise initial wire delivery and reattachment separately from normal Reset edges.</summary>
public static class CircuitLatchOrderTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			WiredAttach( check, rig );
			MissingData( check, rig );
			DisabledData( check, rig );
			InterruptedData( check, rig );
			NativeStore( check, rig );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void WiredAttach( CircuitCheck check, CircuitTestRig rig )
	{
		var data = (CircuitConstant)rig.Spawn( "input.constant" );
		var store = (CircuitConstant)rig.Spawn( "input.constant" );
		var reset = (CircuitConstant)rig.Spawn( "input.constant" );
		Drive( data, 0 );
		Drive( store, 1 );
		Drive( reset, 0 );

		var gate = Attach( rig, data, store, reset );
		check.True( gate.Store && !gate.Reset && gate.Data == 0f && gate.WireInto( "Data" )?.Source == data,
			"ready zero Data reached the newly attached latch with Store high" );
		Value( check, gate, 0, "attach stores ready zero" );
		Drive( data, 43 );
		Value( check, gate, 0, "ready zero is not mistaken for an undelivered Data input" );
		Pulse( store );
		Value( check, gate, 43, "next genuine wired Store samples changed Data" );

		var wire = gate.WireInto( "Store" );
		gate.Enabled = false;
		Drive( data, 61 );
		gate.Enabled = true;
		CircuitSystem.Step( 0 );
		check.True( gate.Store && gate.Data == 61f && wire is not null && gate.WireInto( "Store" ) == wire,
			"reattachment sees the new Data and the exact same held Store wire" );
		Value( check, gate, 43, "reattachment with Store held does not store again" );
		Pulse( store );
		Value( check, gate, 61, "fresh wired Store after reattachment still works" );

		Drive( reset, 1 );
		var resetGate = Attach( rig, data, store, reset );
		check.True( resetGate.Store && resetGate.Reset && resetGate.Data == 61f,
			"initial delivery includes held Store and Reset and nonzero Data" );
		Value( check, resetGate, 0, "Reset wins on initial attachment" );
		Drive( reset, 0 );
		Value( check, resetGate, 0, "initial Reset consumed Store before release" );
		Drive( data, -29 );
		Value( check, resetGate, 0, "changing wired Data after initial Reset does not replay Store" );
		Pulse( store );
		Value( check, resetGate, -29, "fresh edge after initial Reset stores current Data" );
	}

	static void MissingData( CircuitCheck check, CircuitTestRig rig )
	{
		var store = (CircuitConstant)rig.Spawn( "input.constant" );
		var reset = (CircuitConstant)rig.Spawn( "input.constant" );
		Drive( store, 1 );
		Drive( reset, 0 );
		var gate = Attach( rig, null, store, reset );
		check.True( gate.Store && gate.Data == 0f && gate.WireInto( "Data" ) is null,
			"initial Store is high with no Data wire" );
		Value( check, gate, 0, "missing Data defaults to zero" );
		gate.Data = 26.5f;
		CircuitSystem.Step( 0 );
		check.True( gate.Store && gate.Data == 26.5f, "native Data reaches the latch while the original Store is held" );
		Value( check, gate, 0, "native Data after missing Data does not replay initial Store" );
		Pulse( store );
		Value( check, gate, 26.5, "a real Store edge samples Data after missing Data" );
	}

	static void DisabledData( CircuitCheck check, CircuitTestRig rig )
	{
		var root = rig.Keep( new GameObject( false, "circuit_latch_disabled_data" ) );
		var data = root.AddComponent<CircuitConstant>();
		data.CatalogId = "input.constant";
		data.Value = 38.5f;
		var highStore = (CircuitConstant)rig.Spawn( "input.constant" );
		var lowStore = (CircuitConstant)rig.Spawn( "input.constant" );
		var reset = (CircuitConstant)rig.Spawn( "input.constant" );
		Drive( highStore, 1 );
		Drive( lowStore, 0 );
		Drive( reset, 0 );

		var held = Attach( rig, data, highStore, reset );
		var low = Attach( rig, data, lowStore, reset );
		var wire = held.WireInto( "Data" );
		check.True( !data.Active && wire is not null && wire.IsLive && wire.Source == data &&
			held.Store && !low.Store && held.Data == 0f && low.Data == 0f,
			"both valid Data wires lead to an intentionally disabled source during initialization" );
		Value( check, held, 0, "held Store sees default Data while the source is disabled" );
		Value( check, low, 0, "low Store does not record during initialization" );

		root.Enabled = true;
		CircuitSystem.Step( 0 );
		check.True( data.Active && held.Data == 38.5f && low.Data == 38.5f && held.Store && !low.Store &&
			held.WireInto( "Data" ) == wire, "enabling the source delivers Data without changing either Store input" );
		Value( check, held, 0, "enabling the disabled source does not replay held Store" );
		Value( check, low, 0, "enabling the disabled source does not invent a low Store edge" );

		Pulse( highStore );
		Drive( lowStore, 1 );
		Value( check, held, 38.5, "fresh Store after source enable samples Data" );
		Value( check, low, 38.5, "first genuine low-to-high Store samples Data" );
	}

	static void InterruptedData( CircuitCheck check, CircuitTestRig rig )
	{
		var root = rig.Keep( new GameObject( false, "circuit_latch_interrupted_data" ) );
		var data = root.AddComponent<CircuitConstant>();
		data.CatalogId = "input.constant";
		data.CircuitFormat = 2;
		data.Value = 43f;
		var store = (CircuitConstant)rig.Spawn( "input.constant" );
		var reset = (CircuitConstant)rig.Spawn( "input.constant" );
		Drive( store, 1 );
		Drive( reset, 0 );

		// All three sources were active in the copied scene. Data has yet to spawn.
		var gate = Attach( rig, data, store, reset, 7 );
		check.True( gate.Store && !gate.Reset && !data.Active, "initial Store is held while copied Data is still disabled" );
		Value( check, gate, 0, "initial sample waits for copied Data" );

		var policy = CircuitPolicy.Current();
		var savedWork = policy.MaxWorkPerTick;
		try
		{
			policy.MaxWorkPerTick = 0;
			root.Enabled = true;
			check.True( data.Active && CircuitSystem.State().Queued.Contains( data ) &&
				gate.Store && gate.Data == 0f, "Data is queued but has not evaluated under held Store" );
			data.Enabled = false;
			check.True( !CircuitSystem.State().Live.Contains( data ), "Data detached before its first evaluation" );
		}
		finally { policy.MaxWorkPerTick = savedWork; }

		CircuitSystem.Step( 0 );
		check.True( gate.Store && !gate.Reset && !data.Active, "Store remains held through the interrupted sample" );
		Value( check, gate, 0, "detach cancels the pending sample" );
		data.Enabled = true;
		CircuitSystem.Step( 0 );
		check.True( gate.Store && gate.Data == 43f && gate.WireInto( "Data" )?.Source == data,
			"same Data wire delivers after re-enable with Store still held" );
		Value( check, gate, 0, "re-enabled Data cannot replay the cancelled Store edge" );
		Drive( data, 89 );
		Value( check, gate, 0, "new Data still waits for a genuine Store edge" );
		Pulse( store );
		Value( check, gate, 89, "genuine low-to-high Store rearms the interrupted latch" );
	}

	static CircuitLatchGate Attach( CircuitTestRig rig, CircuitConstant data, CircuitConstant store, CircuitConstant reset,
		int copiedInputs = 0 )
	{
		var root = rig.Keep( new GameObject( false, "circuit_latch_order" ) );
		var gate = root.AddComponent<CircuitLatchGate>();
		gate.CatalogId = "gate.latch";
		gate.CircuitFormat = 2;
		// Put the persisted Store wire first, as it can arrive in a saved circuit.
		gate.Wires.Add( new CircuitWire { Source = store, Input = "Store", Output = "Out", Format = 1 } );
		if ( data is not null ) gate.Wires.Add( new CircuitWire { Source = data, Input = "Data", Output = "Out", Format = 1 } );
		gate.Wires.Add( new CircuitWire { Source = reset, Input = "Reset", Output = "Out", Format = 1 } );
		gate.ActiveInputs = copiedInputs;
		root.Enabled = true;
		CircuitSystem.Step( 0 );
		return gate;
	}

	static void NativeStore( CircuitCheck check, CircuitTestRig rig )
	{
		var gate = (CircuitLatchGate)rig.Spawn( "gate.latch" );
		var sender = (CircuitNotGate)rig.Spawn( "gate.not" );
		rig.Feed( sender, "A", true );
		sender.Out.Connections.Add( new SignalConnection { Target = gate, Input = "Store" } );
		gate.Data = 27.5f;
		check.True( !gate.IsWired( "Data" ) && !gate.IsWired( "Store" ) && !gate.Store,
			"native fixture has no Circuit wires and begins with Store low" );
		rig.Feed( sender, "A", false );
		check.True( gate.Store, "stock bool signal reached native Store" );
		Value( check, gate, 27.5, "first live native Store edge samples unconnected native Data" );
		gate.Data = -12.5f;
		Value( check, gate, 27.5, "changed native Data does not replay held native Store" );
		rig.Feed( sender, "A", true );
		rig.Feed( sender, "A", false );
		Value( check, gate, -12.5, "next live native Store edge samples the changed Data" );
	}

	static void Drive( CircuitConstant source, float value )
	{
		CircuitSystem.Step( 0 );
		source.Value = value;
		CircuitSystem.Step( 0 );
	}

	static void Pulse( CircuitConstant source )
	{
		Drive( source, 0 );
		Drive( source, 1 );
	}

	static void Value( CircuitCheck check, CircuitLatchGate gate, double expected, string phase ) =>
		check.Equal( expected, CircuitTestRig.Number( gate ), phase );
}
