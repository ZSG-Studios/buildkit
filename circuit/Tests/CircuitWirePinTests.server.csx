/// <summary>A keypad's PIN set over a wire, and the Secret Constant. Item 103.</summary>
public static class CircuitWirePinTests
{
	public static string Run()
	{
		if ( !Networking.IsHost || Connection.Local is null ) return "requires solo host";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Reading( check );
			Sessions( check );
			Secret( check, rig );
			Keypads( check, rig );
			Wiring( check, rig );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void Reading( CircuitCheck check )
	{
		check.Equal( 10420, CircuitPinWire.Parse( CircuitValue.Of( "0420" ) ), "text keeps its leading zero" );
		check.Equal( 11234, CircuitPinWire.Parse( CircuitValue.Of( 1234.0 ) ), "a whole number is its digits" );
		foreach ( var text in new[] { "", "123", "1234567", "12a4", "-1234", " 1234" } )
			check.Equal( 0, CircuitPinWire.Parse( CircuitValue.Of( text ) ), "refuse text " + text );
		foreach ( var number in new[] { 0.0, 420.0, -1234.0, 1234.5, 1000000.0 } )
			check.Equal( 0, CircuitPinWire.Parse( CircuitValue.Of( number ) ), "refuse number " + number );
	}

	static void Sessions( CircuitCheck check )
	{
		var saved = new CircuitKeypadSession( Guid.NewGuid(), 11111 ) { Wired = 10420 };
		check.Equal( -1, saved.Attempt( 11111, 10 ), "the wire replaces the saved PIN" );
		check.Equal( 1, saved.Attempt( 10420, 20 ), "the wired PIN opens" );
		saved.Wired = 0;
		check.Equal( -1, saved.Attempt( 11111, 30 ), "an empty wire never falls back" );
		check.Equal( 0, saved.AttemptAuthorized( 40 ), "nor approves a guest" );
		check.Equal( 1, saved.AttemptOwner( 50 ), "the owner keeps a way in" );
		saved.Wired = null;
		check.Equal( 1, saved.Attempt( 11111, 60 ), "unwired, the saved PIN is back" );
		saved.Wired = 10420;
		for ( var i = 0; i < 3; i++ ) saved.Attempt( 19999, 70 + i * 2 );
		check.Equal( 0, saved.Attempt( 10420, 76 ), "wrong tries keep their limit" );
	}

	static CircuitConstant Constant( CircuitTestRig rig, string text, bool secret )
	{
		var constant = (CircuitConstant)rig.Spawn( "input.constant" );
		Ownable.Set( constant.GameObject, Connection.Local );
		constant.Secret = secret;
		constant.Message = text;
		CircuitSystem.Step( 0 );
		return constant;
	}

	static void Secret( CircuitCheck check, CircuitTestRig rig )
	{
		var constant = Constant( rig, "0420", true );
		constant.Value = 1234;
		CircuitSystem.Step( 0 );
		check.True( constant.Message == "" && constant.Value == 0, "a secret is never read back" );
		check.Equal( "0420", constant.Output( "Text" ).Text, "but it still works" );
		check.True( !constant.Describe().Contains( "0420" ) && !constant.Describe().Contains( "1234" ), "readouts show dots" );
		var sent = constant.GameObject.Serialize().ToJsonString();
		check.True( !sent.Contains( "0420" ) && !sent.Contains( "1234" ), "nothing to send, save or copy" );
		constant.Secret = false;
		CircuitSystem.Step( 0 );
		check.True( constant.Message == "" && constant.Value == 0, "turning Secret off reveals nothing" );
		var open = Constant( rig, "0420", false );
		check.True( open.Message == "0420" && open.GameObject.Serialize().ToJsonString().Contains( "0420" ), "an ordinary Constant is unchanged" );
	}

	static void Keypads( CircuitCheck check, CircuitTestRig rig )
	{
		var source = Constant( rig, "0420", true );
		var first = Pad( check, rig, source );
		var second = Pad( check, rig, source );
		var empty = Pad( check, rig, Constant( rig, "", true ) );
		check.True( !first.Describe().Contains( "0420" ), "the keypad shows dots" );
		Enter( first, 10420 );
		check.True( first.Output( "Grant" ).IsOn, "the wired PIN grants" );
		Enter( second, 11111 );
		check.True( second.Output( "Deny" ).IsOn, "one Constant, another keypad, a wrong PIN" );
		Enter( empty, 11111 );
		check.True( !empty.Output( "Grant" ).IsOn, "an empty wire never opens" );
		CircuitKeypadHost.Hooks().Submit( new CircuitKeypadRequest
			{ Pad = empty, Caller = Connection.Local, Action = CircuitKeypad.Configure, Entry = 11111 } );
		Enter( empty, 11111 );
		check.True( !empty.Output( "Grant" ).IsOn, "the keypad cannot set a PIN while wired" );
	}

	static CircuitKeypad Pad( CircuitCheck check, CircuitTestRig rig, CircuitConstant source )
	{
		var pad = (CircuitKeypad)rig.Spawn( "input.keypad" );
		Ownable.Set( pad.GameObject, Connection.Local );
		CircuitSystem.Step( 0 );
		check.True( rig.Wire( source, "Text", pad, "PIN" ) is null, "PIN wire" );
		CircuitSystem.Step( 0 );
		CircuitSystem.Step( 0 );
		return pad;
	}

	static void Enter( CircuitKeypad pad, int entry ) => CircuitKeypadHost.Hooks().Submit( new CircuitKeypadRequest
		{ Pad = pad, Caller = Connection.Local, Action = CircuitKeypad.Enter, Entry = entry } );

	static void Wiring( CircuitCheck check, CircuitTestRig rig )
	{
		var open = Constant( rig, "0420", false );
		var pad = Spawned( rig );
		var other = Spawned( rig );
		var first = Link( open, pad );
		check.True( open.Secret && open.Message == "" && open.Output( "Text" ).Text == "0420", "wiring a PIN turns Secret on" );
		var second = Link( open, other );
		Undo( first );
		check.True( open.Secret, "still secret while it sets another PIN" );
		Undo( second );
		check.True( open.Secret, "the second wire did not make it secret, so its undo leaves it" );

		var alone = Constant( rig, "0420", false );
		Undo( Link( alone, Spawned( rig ) ) );
		check.True( !alone.Secret && alone.Message == "0420", "undo gives back what could be read before" );

		var later = Constant( rig, "", false );
		var made = Link( later, Spawned( rig ) );
		later.Message = "1234";
		Undo( made );
		check.True( !later.Secret && later.Message == "", "a PIN typed while secret is not revealed" );

		var off = Constant( rig, "0420", false );
		var screen = Spawned( rig );
		Link( off, screen );
		off.Secret = false;
		CircuitSystem.Step( 0 );
		check.True( !off.Secret, "the owner may turn it off again" );

		var shown = Constant( rig, "0420", true );
		var store = rig.Spawn( "gate.string_length" );
		Ownable.Set( store.GameObject, Connection.Local );
		CircuitSystem.Step( 0 );
		rig.Wire( shown, "Text", store, "A" );
		CircuitSystem.Step( 0 );
		check.True( !store.Describe().Contains( "0420" ), "an input fed by a secret reads as dots" );
	}

	static CircuitKeypad Spawned( CircuitTestRig rig )
	{
		var pad = (CircuitKeypad)rig.Spawn( "input.keypad" );
		Ownable.Set( pad.GameObject, Connection.Local );
		CircuitSystem.Step( 0 );
		return pad;
	}

	// A fresh click group each time, so every wire has its own undo.
	// Script classes keep no mutable statics.
	static readonly int[] group = { 9100 };

	static CircuitWireUndoToken Link( CircuitConstant source, CircuitKeypad pad )
	{
		CircuitSystem.Step( 0 );
		var result = CircuitWiring.Link( new CircuitLinkRequest { Caller = Connection.Local, Source = source, Output = "Text", Target = pad, Input = "PIN", Group = group[0]++ } );
		CircuitSystem.Step( 0 );
		return result.Object.GetComponent<CircuitWireUndoToken>();
	}

	static void Undo( CircuitWireUndoToken token )
	{
		token.RemoveWires();
		CircuitSystem.Flush();
		CircuitSystem.Step( 0 );
	}
}
