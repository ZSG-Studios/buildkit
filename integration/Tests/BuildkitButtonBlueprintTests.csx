/// <summary>A copied Hold has no presser. A released Toggle retains its saved latch.</summary>
public static class BuildkitButtonBlueprintTests
{
	const float High = 12.5f;
	const float Low = -3.25f;

	public static string Run()
	{
		if ( !Networking.IsHost || !Player.FindLocalPlayer().IsValid() ) return "requires a local host pawn";
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -2 );
		try
		{
			// Place both pairs in normal press range without changing the host's press policy.
			rig.Base = rig.Player.WorldPosition;
			Pair( check, rig, false, 80f, "bk_hold" );
			Pair( check, rig, true, -80f, "bk_toggle" );
			Held( check, rig, "Toggle", true, 200f );
			Held( check, rig, "Toggle", false, 350f );
			Held( check, rig, "Reset", true, 500f );
			Held( check, rig, "Reset", false, 650f );
		}
		finally { rig.Clean(); }
		return check.Result();
	}

	static void Settle()
	{
		CircuitSystem.Step( 0 );
		CircuitSystem.Step( 0 );
	}

	// A saved button that is on, with a wire that was already on when it was copied: pasting it is no new press,
	// whether the button or the wire's source arrives first.
	static void Held( BuildkitCheck check, BuildkitRig rig, string input, bool buttonFirst, float x )
	{
		var label = input + (buttonFirst ? " button first" : " source first");
		var button = (CircuitButton)rig.Circuit( "input.button", new Vector3( x, 80, 96 ), "bk_held" );
		var source = (CircuitConstant)rig.Circuit( "input.constant", new Vector3( x + 60f, 80, 96 ), "bk_held_source" );
		button.Toggle = true;
		source.Value = 1;
		Settle();
		var reason = rig.Wire( source, "Out", button, input );
		check.Equal( null, reason, label + " wire" );
		if ( reason != null ) return;
		Settle();
		if ( !button.IsOn ) button.Push( true );
		Settle();
		check.True( button.IsOn && button.Input( input ).IsOn, label + " on before copy" );

		var text = rig.Copy( buttonFirst ? button.GameObject : source.GameObject );
		check.True( !string.IsNullOrEmpty( text ) && rig.LastCount == 2, label + " copy " + rig.LastReason );
		if ( string.IsNullOrEmpty( text ) ) return;
		var roots = rig.Paste( new Vector3( x, -80, 72 ) );
		var copy = BuildkitRig.CircuitOn( roots, "bk_held" ) as CircuitButton;
		var held = BuildkitRig.CircuitOn( roots, "bk_held_source" ) as CircuitConstant;
		check.True( copy.IsValid() && held.IsValid(), label + " paste " + rig.LastReason );
		if ( !copy.IsValid() || !held.IsValid() ) return;
		check.True( roots[0] == (buttonFirst ? copy.GameObject : held.GameObject), label + " arrives in that order" );
		check.True( copy.IsOn, label + " still on as it arrives" );
		Settle();
		check.True( copy.IsOn && copy.Output( "Out" ).IsOn && copy.Input( input ).IsOn, label + " still on after settling" );

		held.Value = 0;
		Settle();
		check.True( copy.IsOn, label + " letting go changes nothing" );
		held.Value = 1;
		Settle();
		check.True( !copy.IsOn && button.IsOn, label + " a new press counts, on the copy alone" );
	}

	static void State( BuildkitCheck check, CircuitButton button, CircuitComponent gate, bool on, string label )
	{
		var value = on ? (double)High : (double)Low;
		check.Equal( on, button.IsOn, label + " IsOn" );
		check.Equal( value, button.Output( "Out" ).Number, label + " button Out" );
		check.Equal( value, gate.Input( "A" ).Number, label + " Add A" );
		check.Equal( value, gate.Output( "Out" ).Number, label + " Add Out" );
	}

	static void Pair( BuildkitCheck check, BuildkitRig rig, bool toggle, float x, string label )
	{
		var at = new Vector3( x, 80, 96 );
		var source = (CircuitButton)rig.Circuit( "input.button", at, label );
		var sink = rig.Circuit( "gate.add", at + new Vector3( x, 0, 0 ), label + "_add" );
		source.Toggle = toggle;
		source.OnValue = High;
		source.OffValue = Low;
		var reason = rig.Wire( source, "Out", sink, "A" );
		check.Equal( null, reason, label + " wire" );
		if ( reason != null ) return;
		var original = sink.WireInto( "A" );
		Settle();
		State( check, source, sink, false, label + " initial" );
		source.PressFrom( rig.Caller, true );
		if ( toggle ) source.PressFrom( rig.Caller, false );
		Settle();
		State( check, source, sink, true, label + " before copy" );
		if ( !source.IsOn ) return;

		var session = BlueprintCallers.For( rig.Caller );
		var previous = session.Clip;
		var text = rig.Copy( source.GameObject );
		var fresh = !string.IsNullOrEmpty( text ) && rig.LastReason is null && rig.LastCount == 2 &&
			session.CopyJob is null && session.Clip != previous && session.Clip?.Data?.Text == text;
		check.True( fresh, label + " copy pair " + rig.LastCount + " " + rig.LastReason );
		if ( !fresh ) return;
		State( check, source, sink, true, label + " after copy" );
		var roots = rig.Paste( new Vector3( x, -80, 72 ) );
		var copy = BuildkitRig.CircuitOn( roots, label ) as CircuitButton;
		var gate = BuildkitRig.CircuitOn( roots, label + "_add" ) as CircuitAddGate;
		var valid = roots.Count == 2 && copy.IsValid() && gate.IsValid() && copy != source && gate != sink &&
			session.Job is { IsDone: true, IsCancelled: false, Spawned: 2 };
		check.True( valid, label + " independent pasted pair " + rig.LastReason );
		if ( !valid ) return;
		Settle();
		var wire = gate.WireInto( "A" );
		check.True( wire != null && wire != original && wire.Source == copy && wire.Output == "Out" &&
			copy.Owner == rig.Caller && gate.Owner == rig.Caller, label + " remapped owned wire" );
		check.True( copy.Toggle == toggle && copy.OnValue == High && copy.OffValue == Low, label + " saved settings" );
		State( check, copy, gate, toggle, label + " pasted before input" );
		State( check, source, sink, true, label + " original after paste" );

		copy.PressFrom( rig.Caller, true );
		Settle();
		State( check, copy, gate, !toggle, label + " fresh press" );
		copy.PressFrom( rig.Caller, false );
		Settle();
		State( check, copy, gate, false, label + " fresh release" );
		State( check, source, sink, true, label + " original independent" );
		if ( toggle ) source.PressFrom( rig.Caller, true );
		source.PressFrom( rig.Caller, false );
		Settle();
		State( check, source, sink, false, label + " original released" );
		State( check, copy, gate, false, label + " copy remains off" );
		check.True( sink.WireInto( "A" ) == original && original?.Source == source &&
			gate.WireInto( "A" ) == wire && wire?.Source == copy, label + " wire identities retained" );
	}
}
