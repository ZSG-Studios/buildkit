public static class CircuitModernTests
{


	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var button = (CircuitButton)rig.Spawn( "input.button" );
			var light = (CircuitLamp)rig.Spawn( "display.lamp" );
			rig.Wire( button, "Out", light, "On" );
			button.Push( true );
			CircuitSystem.Step( 0.02f );
			check.True( light.ShowingLit, "default button turns on light" );
			button.Push( false );
			CircuitSystem.Step( 0.02f );
			check.True( !light.ShowingLit, "release turns off light" );
			light.CastLight = false;
			rig.Wire( button, "Out", light, "Level" );
			button.Push( true );
			CircuitSystem.Step( 0.02f );
			light.Show();
			check.True( light.ShowingTint == CircuitLamp.Quantise( light.OnColor ), "gradient reaches high colour" );
			check.True( !light.GameObject.Components.Get<PointLight>( FindMode.EverythingInSelf ).Enabled, "lens only" );
			var selector = rig.Spawn( "gate.if" );
			var constant = rig.Spawn( "input.constant" );
			check.True( rig.Wire( constant, "Text", selector, "Then" ) is null, "text into Then" );
			rig.Run( 1, 0.02f );
			check.True( selector.Output( "Out" ).Type == CircuitType.String, "an empty Else is empty text beside it" );
			check.True( rig.Wire( button, "Out", selector, "Else" ) is null, "a button into Else beside the text" );
			rig.Run( 1, 0.02f );
			check.True( selector.Output( "Out" ).Same( button.Output( "Out" ) ), "and Else passes as the button sends it" );
			CircuitWiring.Unlink( Connection.Local, selector, "Else" );
			CircuitWiring.Unlink( Connection.Local, selector, "Then" );
			rig.Run( 1, 0.02f );
			check.True( !selector.Output( "Out" ).IsOn, "unwired it sends nothing" );
			var radio = (CircuitWirelessRadio)rig.Spawn( "comms.radio" );
			var other = (CircuitWirelessRadio)rig.Spawn( "comms.radio" );
			var receiver = rig.Spawn( "comms.radio" );
			rig.Feed( radio, "A", 5.0 );
			rig.Feed( other, "A", 7.0 );
			check.True( other.Conflicts.Contains( "A" ) && receiver.Output( "OutA" ).Number == 5, "radio rejects a conflicting sender" );
			var gate = (CircuitMultiGate)rig.Spawn( "gate.and" );
			for ( int i = 0; i < 8; ++i )
				check.True( rig.Wire( button, "Out", gate, CircuitMultiGate.Names[i] ) is null, "auto input " + i );
			CircuitSystem.Step( 0.02f );
			check.True( gate.Output( "Out" ).IsOn && gate.Ports.Inputs.Count == 8, "eight high inputs" );
			CircuitWiring.Unlink( Connection.Local, gate, "C" );
			check.True( !gate.Output( "Out" ).IsOn && gate.CanForget( "C" ), "missing interlock stays low" );
			gate.Forget( "C" );
			CircuitSystem.Step( 0.02f );
			check.True( gate.Output( "Out" ).IsOn && gate.IsWired( "H" ), "manual removal preserves later inputs" );
			var placed = rig.Keep( CircuitSpawner.Spawn( new CircuitSpawnRequest { Entry = "gate.and", Caller = Connection.Local,
				Surface = new Transform( new Vector3( -5000, 2700, 7200 ), Rotation.Identity ) } ).Object );
			Ownable.Set( placed, Connection.Local );
			placed.Enabled = true;
			var previous = placed.GetComponent<CircuitAndGate>();
			var sink = rig.Spawn( "gate.not" );
			rig.Wire( button, "Out", previous, "A" );
			rig.Wire( previous, "Out", sink, "A" );
			var change = new CircuitEditRequest { Caller = Connection.Local, Entry = "gate.or", Target = previous, Scale = 1,
				Hooks = new CircuitPlaceHooks { Apply = (target, settings) => { } } };
			check.Equal( "circuit.refuse.confirm_change", CircuitEdit.Apply( change ), "preview before changing gate" );
			check.True( previous.IsWired( "A" ) && sink.IsWired( "A" ), "preview leaves wires intact" );
			change.Confirmed = true;
			check.Equal( null, CircuitEdit.Apply( change ), "change to OR" );
			check.True( placed.GetComponent<CircuitOrGate>().IsValid() && !sink.IsWired( "A" ), "gate replaced and downstream reset" );
			var motion = rig.Spawn( "sensor.gps" );
			check.Equal( 10, motion.Ports.Outputs.Count, "ten motion measurements" );
			var pulse = (CircuitPulseGate)rig.Spawn( "gate.pulse" );
			var counter = rig.Spawn( "gate.counter" );
			pulse.Interval = 0.02f;
			rig.Wire( pulse, "Out", counter, "Increment" );
			rig.Feed( pulse, "Run", true );
			for ( int i = 0; i < 50; ++i ) CircuitSystem.Step( 0.02f );
			check.Equal( 25.0, CircuitTestRig.Number( counter, "Count" ), "25 complete edges per second" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
