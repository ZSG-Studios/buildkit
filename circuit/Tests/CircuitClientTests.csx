/// <summary>
/// What players see and send: hints only for actions that do something, the place tool's reload
/// clearing copied settings, catalogue search by shown names, the chip editor's discard guard,
/// chip uploads cut and paced to the host's synced chunk limits, copies capped to them, readouts
/// forgotten when the watch moves, the host's synced list of wired inputs (for unwiring on
/// clients), sound stops only after a start, and lamps and indicators sending their look at most
/// IndicatorUpdatesPerSecond.
/// </summary>
public static class CircuitClientTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Stage( check, "Hints", () => Hints( check, rig ) );
			Stage( check, "Search", () => Search( check ) );
			Stage( check, "Guard", () => Guard( check ) );
			Stage( check, "Upload", () => Upload( check, rig ) );
			Stage( check, "Watcher", () => Watcher( check, rig ) );
			Stage( check, "Wired", () => Wired( check, rig ) );
			Stage( check, "Sound", () => Sound( check, rig ) );
			Stage( check, "Indicator", () => Indicator( check, rig ) );
			Stage( check, "Lamp", () => Lamp( check, rig ) );
		}
		finally
		{
			CircuitHost.Limits().Reset();
			CircuitChipPolicy.Current().Reset();
			CircuitLimits.Reset();
			rig.Dispose();
		}

		return check.Result();
	}

	static void Stage( CircuitCheck check, string name, System.Action run )
	{
		try
		{
			run();
		}
		catch ( Exception exception )
		{
			check.True( false, $"{name} threw: {exception.Message}" );
		}
		finally
		{
			CircuitHost.Limits().Reset();
			CircuitChipPolicy.Current().Reset();
			CircuitLimits.Reset();
		}
	}

	static void Hints( CircuitCheck check, CircuitTestRig rig )
	{
		var gate = rig.Spawn( "gate.add" );
		var other = rig.Spawn( "gate.add" );
		check.Equal( null, CircuitInspectTool.PinHint( null, null ), "inspect: no Pin hint at nothing" );
		check.Equal( "#circuit.hint.pin", CircuitInspectTool.PinHint( gate, other ), "Pin over a component" );
		check.Equal( "#circuit.hint.unpin", CircuitInspectTool.PinHint( gate, gate ), "Unpin over the pinned one" );

		check.Equal( null, CircuitChipTool.ChipHint( false, "#circuit.chip.hint.copy" ), "chip: no Copy hint without a chip aimed" );
		check.Equal( "#circuit.chip.hint.copy", CircuitChipTool.ChipHint( true, "#circuit.chip.hint.copy" ), "Copy over a chip" );

		// The chip tool's own hints follow what it is aimed at (Aim runs from its OnControl).
		var chipRig = new CircuitChipTestRig();
		try
		{
			AimChipTool( check, rig, chipRig.Chip( "@outputs Out\nOut = 1" ).GameObject );
		}
		finally
		{
			chipRig.Dispose();
		}

		var input = gate.Ports.FindInput( "A" );
		var output = gate.Ports.FindOutput( "Out" );
		check.Equal( "#circuit.hint.clear", CircuitWireTool.ReloadHint( 1, gate, input ), "wire: Clear while something is picked" );
		check.Equal( null, CircuitWireTool.ReloadHint( 0, gate, input ), "no Unwire on an unwired input" );
		check.Equal( null, CircuitWireTool.ReloadHint( 0, gate, output ), "nor on an output" );
		check.Equal( null, rig.Wire( other, "Out", gate, "A" ), "wired" );
		check.Equal( "#circuit.hint.unwire", CircuitWireTool.ReloadHint( 0, gate, input ), "Unwire on a wired input" );

		var holder = rig.Object( "circuit_test_place_tool" );
		var place = holder.AddComponent<CircuitPlaceTool>( false );
		check.Equal( null, place.ResetHint, "place: no reload hint without copied settings" );
		place.Settings = "{}";
		check.Equal( "#circuit.hint.reset_settings", place.ResetHint, "Reset settings once copied" );
		place.ResetSettings();
		check.True( place.Settings is null && place.ResetHint is null, "reload drops them" );
	}

	static void AimChipTool( CircuitCheck check, CircuitTestRig rig, GameObject chipGo )
	{
		var surface = rig.Object( "circuit_test_hint_surface" );
		var chipTool = rig.Object( "circuit_test_hint_chip_tool" ).AddComponent<CircuitChipTool>( false );
		chipTool.Aim( new ToolMode.SelectionPoint { GameObject = chipGo, LocalTransform = new Transform() } );
		check.True( chipTool.AimedChip, "chip tool: sees the chip it is aimed at" );
		check.Equal( "#circuit.chip.hint.upload", chipTool.PrimaryHint, "primary reprograms a chip" );
		check.Equal( "#circuit.chip.hint.copy", chipTool.CopyHint, "Copy hint over a chip" );
		check.Equal( "#circuit.chip.hint.reset", chipTool.ResetHint, "Restart hint over a chip" );
		chipTool.Aim( new ToolMode.SelectionPoint { GameObject = surface, LocalTransform = new Transform() } );
		check.True( !chipTool.AimedChip, "a plain surface is no chip" );
		check.Equal( "#circuit.chip.hint.place", chipTool.PrimaryHint, "primary places over a surface" );
		check.Equal( null, chipTool.CopyHint, "no Copy hint off a chip" );
		check.Equal( null, chipTool.ResetHint, "no Restart hint off a chip" );
		chipTool.Aim( default );
		check.True( !chipTool.IsValidState, "nothing aimed is not a valid place" );
	}

	static void Search( CircuitCheck check )
	{
		bool Finds( string search, string id ) => CircuitCatalog.All().Where( x => x.Matches( search ) ).Any( x => x.Id == id );

		check.True( Finds( "join", "gate.string_concat" ), "'join' finds Join text" );
		check.True( Finds( "sine", "gate.sin" ), "'sine' finds Sine" );
		check.True( Finds( "square root", "gate.sqrt" ), "'square root' finds it" );
		check.True( Finds( "sensors", "sensor.gps" ), "'sensors' finds the sensor category" );
		check.True( Finds( "chips", "chip" ) || CircuitCatalog.Find( "chip" ) is null, "'chips' finds the chip" );
		check.True( Finds( "greater than", "gate.greater" ) || CircuitCatalog.Find( "gate.greater" ) is null, "'greater than' finds it" );
		var everything = CircuitCatalog.All().Count;
		check.True( CircuitCatalog.All().Count( x => x.Matches( "circuit" ) ) < everything / 2, "'circuit' doesn't match every entry by its key" );
		check.Equal( 0, CircuitCatalog.All().Count( x => x.Matches( "." ) ), "nor does '.'" );
	}

	static void Guard( CircuitCheck check )
	{
		var guard = new CircuitChipDiscardGuard();
		check.True( guard.Allow( "new", "a", "a", 10, false ), "nothing unsaved: goes ahead at once" );
		check.True( !guard.Allow( "new", "b", "a", 10, false ), "unsaved: the first press is refused" );
		check.True( guard.Allow( "new", "b", "a", 11, false ), "the second within the window goes ahead" );
		check.True( !guard.Allow( "open", "b", "a", 20, false ), "a new first press" );
		check.True( !guard.Allow( "new", "b", "a", 20.5, false ), "another action doesn't count as the second" );
		check.True( !guard.Allow( "new", "b", "a", 30, false ), "nor does one after the window" );
		check.True( !guard.Allow( "delete", "a", "a", 40, true ), "delete always asks" );
		check.True( guard.Allow( "delete", "a", "a", 41, true ), "and goes ahead the second time" );
	}

	// Uploads are cut to the host's synced chunk size and paced under its synced chunk rate;
	// copies take at most the host's MaxChunks chunks of at most its chunk size.
	static void Upload( CircuitCheck check, CircuitTestRig rig )
	{
		var policy = CircuitChipPolicy.Current();
		var holder = rig.Object( "circuit_test_chip_tool_client" );
		var tool = holder.AddComponent<CircuitChipTool>( false );

		policy.ChunkChars = 100;
		policy.ChunksPerSecond = 5;
		policy.MaxSourceChars = 2904;
		tool.ShareHostState();
		check.Equal( 100, tool.HostChunkChars, "the host shares its chunk size" );
		check.Equal( 5, tool.HostChunksPerSecond, "and its rate" );
		check.Equal( 70, tool.HostMaxChunks, "and its chunk count" );

		// A client whose own policy is the default still cuts to the host's size.
		policy.Reset();
		check.Equal( 100, tool.ChunkChars, "chunks follow the host's size, not this machine's policy" );
		var chunks = tool.Cut( new string( 'x', 250 ) );
		check.Equal( 3, chunks.Count, "250 characters in 100-character chunks" );
		check.True( chunks.All( x => x.Length <= 100 ) && string.Concat( chunks ).Length == 250, "cut whole" );
		check.Equal( 3, tool.SendRate, "sent a little under the host's rate" );

		// Copies: over the host's chunk size or count is refused (the old fixed cap was 64).
		check.True( !tool.TakeDownload( 0, 1, new string( 'x', 101 ) ), "a copied chunk over the host's size is dropped" );
		check.True( !tool.TakeDownload( 0, 71, "x" ), "more chunks than the host's MaxChunks are refused" );
		var packed = new CircuitChipBundle { Source = "@persist N\nN = 1" }.Pack();
		check.True( packed.Length <= 100, "a small program fits one chunk" );
		check.True( tool.TakeDownload( 0, 1, packed ), "a copy within the limits arrives" );
		check.Equal( "@persist N\nN = 1", tool.Source, "into the editor" );
		check.Equal( tool.Source, tool.SavedSource, "as the saved text, so nothing counts as unsaved" );
	}

	static void Watcher( CircuitCheck check, CircuitTestRig rig )
	{
		var first = rig.Spawn( "gate.add" );
		var second = rig.Spawn( "gate.add" );
		var watcher = new CircuitWatcher();
		check.True( watcher.Due( first, 0 ), "watching the first" );
		first.Readout = "old";
		second.Readout = "older";
		check.True( watcher.Due( second, 1 ), "moving to the second" );
		check.True( first.Readout is null, "the old watch's readout is forgotten" );
		check.True( second.Readout is null, "and the new one shows nothing until the host sends a fresh one" );
	}

	// The host keeps a synced list of wired inputs, so a client can tell an input is wired (and
	// send the unwire) though Wires itself isn't synced.
	static void Wired( CircuitCheck check, CircuitTestRig rig )
	{
		var source = rig.Spawn( "gate.add" );
		var target = rig.Spawn( "gate.add" );
		check.Equal( "", target.WiredInputs, "nothing wired" );
		check.Equal( null, rig.Wire( source, "Out", target, "B" ), "wired B" );
		check.True( target.WiredInputs.Contains( ",B," ), "the synced list names B" );
		check.True( target.IsWired( "B" ) && !target.IsWired( "A" ), "B reads as wired, A not" );
		check.Equal( null, CircuitWiring.Unlink( Connection.Local, target, "B" ), "unwired B" );
		check.True( !target.WiredInputs.Contains( ",B," ), "unwiring takes it off the list" );
	}

	static void Sound( CircuitCheck check, CircuitTestRig rig )
	{
		var emitter = (CircuitSoundEmitter)rig.Spawn( "display.sound_emitter" );
		var stopped = emitter.Stopped;
		emitter.Stop();
		check.Equal( stopped, emitter.Stopped, "nothing playing: no stop is broadcast" );
		check.True( emitter.Start( 5000 ), "played" );
		emitter.Stop();
		check.Equal( stopped + 1, emitter.Stopped, "a stop after a start is broadcast" );
		emitter.Stop();
		check.Equal( stopped + 1, emitter.Stopped, "once" );

		// Toggling Play every tick past the sound rate sends no more stops than starts.
		CircuitHost.Limits().SoundsPerSecond = 1;
		var played = emitter.Played;
		stopped = emitter.Stopped;
		for ( var i = 0; i < 10; i++ )
		{
			rig.Feed( emitter, "Play", true );
			rig.Feed( emitter, "Play", false );
		}

		check.True( emitter.Stopped - stopped <= emitter.Played - played, $"stops ({emitter.Stopped - stopped}) never outnumber starts ({emitter.Played - played})" );
	}

	static void Indicator( CircuitCheck check, CircuitTestRig rig )
	{
		CircuitHost.Limits().IndicatorUpdatesPerSecond = 2;
		var indicator = (CircuitIndicator)rig.Spawn( "display.indicator" );
		indicator.OffValue = 0;
		indicator.OnValue = 100;
		var sends = indicator.Sends;
		for ( var i = 1; i <= 20; i++ ) rig.Feed( indicator, "A", (double)i );
		check.True( indicator.Sends - sends <= 2, $"20 changes in one second send at most IndicatorUpdatesPerSecond ({indicator.Sends - sends})" );
		check.Near( 0.2f, indicator.Showing, 0.003f, "the latest level waits to be sent" );
		check.True( CircuitSystem.State().Thinkers.Contains( indicator ), "and the indicator thinks while it waits" );

		indicator.Send( Time.NowDouble + 2 );
		check.Near( 0.2f, indicator.Level, 0.003f, "a second later the latest level is sent" );
		CircuitSystem.Step( 0.02f );
		check.True( !CircuitSystem.State().Thinkers.Contains( indicator ), "then it sleeps" );

		sends = indicator.Sends;
		check.Equal( CircuitIndicator.Quantise( 0.2f ), CircuitIndicator.Quantise( 0.2f + 0.0004f ), "a change under 1/255 rounds to the same level" );
	}

	static void Lamp( CircuitCheck check, CircuitTestRig rig )
	{
		CircuitHost.Limits().IndicatorUpdatesPerSecond = 2;
		var lamp = (CircuitLamp)rig.Spawn( "display.lamp" );
		rig.Feed( lamp, "On", true );
		var sends = lamp.Sends;
		for ( var i = 1; i <= 20; i++ ) rig.Feed( lamp, "Color", new Vector3( i * 10, 0, 0 ) );
		check.True( lamp.Sends - sends <= 2, $"20 colour changes in one second send at most IndicatorUpdatesPerSecond ({lamp.Sends - sends})" );
		check.Near( 200f / 255f, lamp.ShowingTint.r, 0.003f, "the latest colour waits" );
		lamp.Send( Time.NowDouble + 2 );
		check.Near( 200f / 255f, lamp.Tint.r, 0.003f, "and is sent later" );
	}
}
