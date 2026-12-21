/// <summary>An initially high Reset must suppress even a transient Count pulse during paste.</summary>
public static class BuildkitCounterResetTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		RoundTrip( check, "Increment", 2.5 );
		RoundTrip( check, "Decrement", -2.5 );
		return check.Result();
	}

	static void RoundTrip( BuildkitCheck check, string input, double expected )
	{
		var rig = new BuildkitRig( -2 );
		try
		{
			var witness = (CircuitCounterGate)rig.Circuit( "gate.counter", Vector3.Zero, "bp_count_witness" );
			var subject = (CircuitCounterGate)rig.Circuit( "gate.counter", Vector3.Forward * 96f, "bp_count_subject" );
			var clock = (CircuitButton)rig.Circuit( "input.button", Vector3.Right * 96f, "bp_count_clock" );
			var reset = (CircuitConstant)rig.Circuit( "input.constant", Vector3.Left * 96f, "bp_count_reset" );
			subject.Step = 2.5f;
			clock.Toggle = true;
			reset.Value = 1;
			Settle();
			// A separate downstream Counter is never reset by the subject's source.
			var witnessWire = rig.Wire( subject, "Count", witness, "Increment" );
			var clockWire = rig.Wire( clock, "Out", subject, input );
			var resetWire = rig.Wire( reset, "Out", subject, "Reset" );
			check.Equal( null, witnessWire, input + " wire pulse witness" );
			check.Equal( null, clockWire, input + " wire clock" );
			check.Equal( null, resetWire, input + " wire Reset" );
			if ( witnessWire is not null || clockWire is not null || resetWire is not null ) return;
			Press( clock );
			check.True( clock.IsOn && High( subject, input ) && subject.Reset, input + " original clock and Reset held high" );
			check.Equal( 0.0, Count( subject ), input + " original held Reset suppresses Count" );
			check.Equal( 0.0, Count( witness ), input + " original pulse witness is quiet" );

			var text = rig.Copy( witness.GameObject );
			var copied = !string.IsNullOrEmpty( text ) && rig.LastReason is null && rig.LastCount == 4;
			check.True( copied, input + " connected witness copy includes four roots " + rig.LastReason );
			if ( !copied ) return;
			var roots = rig.Paste( Vector3.Up * 480f );
			rig.Track( roots );
			var pulse = BuildkitRig.CircuitOn( roots, "bp_count_witness" ) as CircuitCounterGate;
			var gate = BuildkitRig.CircuitOn( roots, "bp_count_subject" ) as CircuitCounterGate;
			var button = BuildkitRig.CircuitOn( roots, "bp_count_clock" ) as CircuitButton;
			var clear = BuildkitRig.CircuitOn( roots, "bp_count_reset" ) as CircuitConstant;
			var valid = roots.Count == 4 && pulse.IsValid() && gate.IsValid() && button.IsValid() && clear.IsValid() &&
				pulse != witness && gate != subject && button != clock && clear != reset &&
				pulse.WireInto( "Increment" )?.Source == gate && pulse.WireInto( "Increment" )?.Output == "Count" &&
				pulse.WireInto( "Reset" ) is null && gate.WireInto( input )?.Source == button &&
				gate.WireInto( "Reset" )?.Source == clear;
			check.True( valid, input + " distinct remapped paste " + rig.LastReason );
			if ( !valid ) return;

			var witnessIndex = roots.IndexOf( pulse.GameObject );
			var gateIndex = roots.IndexOf( gate.GameObject );
			var buttonIndex = roots.IndexOf( button.GameObject );
			var resetIndex = roots.IndexOf( clear.GameObject );
			check.True( witnessIndex < gateIndex && buttonIndex < resetIndex && resetIndex == roots.Count - 1,
				input + " witness activates before subject, held Button before Reset, and Reset last: " +
				string.Join( ",", roots.Select( root => root.Name ) ) );
			check.Equal( 0.0, Count( pulse ), input + " no downstream pulse during paste" );
			Settle();
			check.True( gate.Step == 2.5f && button.Toggle && button.IsOn && High( gate, input ) && gate.Reset && clear.Value == 1,
				input + " copied Counter restored Step and held input levels" );
			check.Equal( 0.0, Count( gate ), input + " copy starts at zero under Reset" );
			check.Equal( 0.0, Count( pulse ), input + " witness records no transient Count after settling" );

			clear.Value = 0;
			Settle();
			check.True( !gate.Reset && High( gate, input ) && button.IsOn, input + " stays held when Reset is released" );
			check.Equal( 0.0, Count( gate ), input + " does not replay on Reset release" );
			check.Equal( 0.0, Count( pulse ), input + " Reset release produces no downstream pulse" );
			Press( button );
			check.True( !High( gate, input ), input + " returns low" );
			Press( button );
			check.Equal( expected, Count( gate ), input + " genuine edge applies Step once" );
			check.True( pulse.Increment, input + " nonzero Count is high at the witness" );
			check.Equal( 1.0, Count( pulse ), input + " witness sees exactly one genuine downstream edge" );
			Settle();
			check.Equal( expected, Count( gate ), input + " held input does not repeat" );
			check.Equal( 1.0, Count( pulse ), input + " witness sees no repeated edge" );

			check.True( clock.IsOn && High( subject, input ) && subject.Reset && reset.Value == 1 &&
				subject.WireInto( input )?.Source == clock && subject.WireInto( "Reset" )?.Source == reset &&
				witness.WireInto( "Increment" )?.Source == subject, input + " original input levels and wires stay independent" );
			check.Equal( 0.0, Count( subject ), input + " original Count remains zero" );
			check.Equal( 0.0, Count( witness ), input + " original pulse witness remains quiet" );
		}
		finally { rig.Clean(); }
	}

	static double Count( CircuitCounterGate gate ) => BuildkitRig.Number( gate, "Count" );

	static bool High( CircuitCounterGate gate, string input ) => gate.Input( input )?.IsOn == true;

	static void Settle()
	{
		CircuitSystem.Step( 0 );
		CircuitSystem.Step( 0 );
	}

	static void Press( CircuitButton button )
	{
		button.Push( true );
		button.Push( false );
		Settle();
	}
}
