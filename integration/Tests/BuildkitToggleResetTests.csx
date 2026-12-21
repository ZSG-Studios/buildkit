/// <summary>With In high and Reset attaching last, count one initial Toggle edge only when Reset is low.</summary>
public static class BuildkitToggleResetTests
{
	public static string Run()
	{
		var high = Case( true );
		var low = Case( false );
		if ( high == "" && low == "" ) return "";
		return (high == "" ? "" : "Reset high: " + high) + (high != "" && low != "" ? "; " : "") +
			(low == "" ? "" : "Reset low: " + low);
	}

	static string Case( bool heldReset )
	{
		var check = new BuildkitCheck();
		var initial = heldReset ? 0.0 : 1.0;
		var rig = new BuildkitRig( -2 );
		try
		{
			// The Counter listens only to Out. Its count survives a transient pulse followed by Reset.
			var witness = (CircuitCounterGate)rig.Circuit( "gate.counter", Vector3.Zero, "bp_toggle_witness" );
			var original = (CircuitToggleGate)rig.Circuit( "gate.toggle", Vector3.Forward * 96f, "bp_toggle" );
			var trigger = (CircuitButton)rig.Circuit( "input.button", Vector3.Right * 96f, "bp_toggle_in" );
			var clear = (CircuitConstant)rig.Circuit( "input.constant", Vector3.Left * 96f, "bp_toggle_reset" );
			trigger.Toggle = true;
			clear.Value = heldReset ? 1 : 0;
			Settle();
			check.Equal( null, rig.Wire( original, "Out", witness, "Increment" ), "Toggle to witness" );
			check.Equal( null, rig.Wire( trigger, "Out", original, "In" ), "Toggle In" );
			check.Equal( null, rig.Wire( clear, "Out", original, "Reset" ), "Toggle Reset" );
			Settle();
			Press( trigger );
			check.True( trigger.IsOn && original.In && original.Reset == heldReset, "original In high and configured Reset" );
			Initial( check, original, witness, heldReset, "original before copy" );
			if ( check.Result() != "" ) return check.Result();

			var text = rig.Copy( witness.GameObject );
			if ( string.IsNullOrEmpty( text ) || rig.LastReason != null || rig.LastCount != 4 )
				return "Toggle connected copy " + rig.LastCount + " " + rig.LastReason;
			var roots = rig.Paste( Vector3.Up * 480f );
			rig.Track( roots );
			var counter = BuildkitRig.CircuitOn( roots, "bp_toggle_witness" ) as CircuitCounterGate;
			var gate = BuildkitRig.CircuitOn( roots, "bp_toggle" ) as CircuitToggleGate;
			var button = BuildkitRig.CircuitOn( roots, "bp_toggle_in" ) as CircuitButton;
			var reset = BuildkitRig.CircuitOn( roots, "bp_toggle_reset" ) as CircuitConstant;
			if ( roots.Count != 4 || !counter.IsValid() || !gate.IsValid() || !button.IsValid() || !reset.IsValid() ||
				counter == witness || gate == original || button == trigger || reset == clear )
				return "Toggle expected four independent pasted roots " + rig.LastReason;
			check.True( Wiring( gate, counter, button, reset ), "Toggle remapped In, Reset and independent witness" );
			var order = string.Join( ",", roots.Select( x => x.Name ) );
			var first = counter.Output( "Count" ).Number;
			Log.Info( $"memoryBP Toggle order={order} In={gate.In} Reset={gate.Reset} downstream={first}" );
			check.True( roots[0] == counter.GameObject && roots[1] == gate.GameObject &&
				roots[2] == button.GameObject && roots[3] == reset.GameObject, "Toggle listener first, Reset last " + order );
			if ( heldReset ) Silent( check, gate, counter, "Toggle first paste step", 0.0 );
			Settle();
			check.True( button.Toggle && button.IsOn && reset.Value == clear.Value && gate.In && gate.Reset == heldReset,
				"Toggle pasted high In and configured Reset" );
			Initial( check, gate, counter, heldReset, "Toggle settled under Reset" );
			if ( !heldReset )
			{
				CircuitSystem.MarkDirty( gate );
				Settle();
				Initial( check, gate, counter, false, "Toggle held after first capture" );
				reset.Value = 1;
				Settle();
				check.True( gate.In && gate.Reset, "Toggle Reset asserted while In high" );
				Silent( check, gate, counter, "Toggle Reset suppression", initial );
			}

			reset.Value = 0;
			Settle();
			check.True( gate.In && !gate.Reset, "Toggle Reset released with In still high" );
			Silent( check, gate, counter, "Toggle Reset release", initial );
			CircuitSystem.MarkDirty( gate );
			Settle();
			check.True( gate.In && !gate.Reset, "Toggle remains held after release" );
			Silent( check, gate, counter, "Toggle no held replay", initial );
			Press( button );
			check.True( !gate.In && !gate.Reset, "Toggle In rearmed low" );
			Silent( check, gate, counter, "Toggle falling edge", initial );
			Press( button );
			check.True( gate.In && !gate.Reset && gate.Output( "Out" ).IsOn && counter.Increment,
				"Toggle fresh rising edge reaches witness" );
			check.Equal( initial + 1.0, counter.Output( "Count" ).Number, "Toggle exactly one new downstream edge" );
			check.True( trigger.IsOn && clear.Value == (heldReset ? 1 : 0) && original.In && original.Reset == heldReset &&
				Wiring( original, witness, trigger, clear ), "original held levels and wiring unchanged" );
			Initial( check, original, witness, heldReset, "original after pasted edits" );
		}
		finally { rig.Clean(); }
		return check.Result();
	}

	static bool Wiring( CircuitToggleGate gate, CircuitCounterGate counter, CircuitButton button, CircuitConstant reset )
	{
		return gate.WireInto( "In" )?.Source == button && gate.WireInto( "Reset" )?.Source == reset &&
			counter.WireInto( "Increment" )?.Source == gate && counter.WireInto( "Increment" )?.Output == "Out" &&
			counter.WireInto( "Reset" ) is null && counter.WireInto( "Decrement" ) is null;
	}

	static void Initial( BuildkitCheck check, CircuitToggleGate gate, CircuitCounterGate counter, bool heldReset, string phase )
	{
		if ( heldReset ) Silent( check, gate, counter, phase, 0.0 );
		else
		{
			check.True( gate.Output( "Out" ).IsOn && counter.Increment, phase + " Out high" );
			check.Equal( 1.0, counter.Output( "Count" ).Number, phase + " one initial pulse" );
		}
	}

	static void Silent( BuildkitCheck check, CircuitToggleGate gate, CircuitCounterGate counter, string phase, double previous )
	{
		check.True( !gate.Output( "Out" ).IsOn && !counter.Increment, phase + " Out low" );
		check.Equal( previous, counter.Output( "Count" ).Number, phase + " no downstream pulse" );
	}

	static void Press( CircuitButton button )
	{
		button.Push( true );
		button.Push( false );
		Settle();
	}

	static void Settle()
	{
		CircuitSystem.Step( 0 );
		CircuitSystem.Step( 0 );
	}
}
