/// <summary>Blueprints retain a Listen toggle latch, but no live key holder.</summary>
public static class BuildkitListenBlueprintTests
{
	public static string Run()
	{
		if ( !Networking.IsHost || Connection.Local is null || Connection.All.Count() != 1 )
			return "requires disposable solo host";

		var rig = new BuildkitRig( -2 );
		var check = new BuildkitCheck();
		try
		{
			RoundTrip( check, rig, false, 7, -37.5f, 0f, 480f );
			RoundTrip( check, rig, true, 8, 22.75f, 240f, 960f );
		}
		finally { rig.Clean(); }
		return check.Result();
	}

	static void RoundTrip( BuildkitCheck check, BuildkitRig rig, bool toggle, int pad, float onValue, float x, float height )
	{
		var label = toggle ? "Toggle" : "Hold";
		var keyName = "bk_listen_" + label;
		var sinkName = "bk_listen_sink_" + label;
		var origin = Vector3.Forward * x;
		var source = (CircuitNumpadInput)rig.Circuit( "input.numpad", origin, keyName );
		var sink = (CircuitAddGate)rig.Circuit( "gate.add", origin + Vector3.Forward * 80f, sinkName );
		source.Pad = pad;
		source.OnValue = onValue;
		source.Toggle = toggle;
		var scene = source.Scene;
		var hasSender = scene.GetAllComponents<CircuitNumpadOutput>().Any( item =>
			item.Active && item.Owner == rig.Caller && item.Pad == pad );
		check.True( !hasSender, label + " no sender on the owner and pad" );
		if ( hasSender ) return;

		var reason = rig.Wire( source, "Out", sink, "A" );
		check.Equal( null, reason, label + " wired numeric output" );
		if ( reason is not null ) return;
		var originalWire = sink.WireInto( "A" );
		CheckState( check, source, sink, false, onValue, label + " initial" );
		Press( source, true );
		if ( toggle ) Press( source, false );
		CheckState( check, source, sink, true, onValue, label + " active before capture" );

		var session = BlueprintCallers.For( rig.Caller );
		var previous = session.Clip;
		var text = rig.Copy( source.GameObject );
		var fresh = !string.IsNullOrEmpty( text ) && rig.LastReason is null && rig.LastCount == 2 &&
			session.CopyJob is null && session.Clip != previous && session.Clip?.Data?.Text == text;
		check.True( fresh, label + " fresh Listen and sink clip " + rig.LastReason );
		if ( !fresh ) return;

		var roots = rig.Paste( Vector3.Up * height );
		rig.Track( roots );
		var job = session.Job;
		check.True( job != null && job.IsDone && !job.IsCancelled && job.Refusal is null && job.Spawned == 2,
			label + " paste completes" );
		var copy = BuildkitRig.CircuitOn( roots, keyName ) as CircuitNumpadInput;
		var receiver = BuildkitRig.CircuitOn( roots, sinkName ) as CircuitAddGate;
		var distinct = roots.Count == 2 && copy.IsValid() && receiver.IsValid() && copy != source && receiver != sink;
		check.True( distinct, label + " distinct Listen and sink copies" );
		if ( !distinct ) return;
		var copyWire = receiver.WireInto( "A" );
		check.True( copy.Owner == rig.Caller && receiver.Owner == rig.Caller &&
			copy.Toggle == toggle && copy.Pad == pad && copy.OnValue == onValue &&
			copyWire is not null && copyWire != originalWire && copyWire.Source == copy && copyWire.Output == "Out",
			label + " copied settings and remapped output wire" );

		CheckState( check, copy, receiver, toggle, onValue, label + " pasted before any input" );
		CircuitSystem.Step( 0 );
		CheckState( check, copy, receiver, toggle, onValue, label + " pasted after the channel settles" );
		Press( copy, true );
		CheckState( check, copy, receiver, !toggle, onValue, label + " fresh press" );
		Press( copy, false );
		CheckState( check, copy, receiver, false, onValue, label + " release" );
		Press( copy, true );
		CheckState( check, copy, receiver, true, onValue, label + " second fresh press" );
		Press( copy, false );
		CheckState( check, copy, receiver, toggle, onValue, label + " second release" );
		CheckState( check, source, sink, true, onValue, label + " original unaffected by the copy" );
		check.True( sink.WireInto( "A" ) == originalWire && originalWire?.Source == source &&
			receiver.WireInto( "A" ) == copyWire, label + " exact wires unchanged" );
		Press( source, false );
	}

	static void Press( CircuitNumpadInput source, bool down )
	{
		CircuitSystem.Step( 0 );
		source.PressKey( down );
		CircuitSystem.Step( 0 );
	}

	static void CheckState( BuildkitCheck check, CircuitNumpadInput listen, CircuitAddGate sink, bool on,
		float onValue, string phase )
	{
		var expected = on ? (double)onValue : 0.0;
		check.Equal( on, listen.IsOn, phase + " Listen state" );
		check.Equal( expected, BuildkitRig.Number( listen ), phase + " Listen numeric output" );
		check.Equal( expected, sink.Input( "A" )?.Number ?? double.NaN, phase + " wired numeric input" );
		check.Equal( expected, BuildkitRig.Number( sink ), phase + " sink result" );
	}
}
