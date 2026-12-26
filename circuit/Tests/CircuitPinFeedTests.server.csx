using System.Text.Json.Nodes;

/// <summary>Locking what feeds a PIN leaves the owner's own ways of setting it alone.</summary>
public static class CircuitPinFeedTests
{
	public static string Run()
	{
		if ( !Networking.IsHost || Connection.Local is null ) return "requires solo host";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var source = Own( rig, "input.constant" );
			var join = (CircuitStringConcatGate)Own( rig, "gate.string_concat" );
			var free = Own( rig, "gate.string_concat" );
			var pad = Own( rig, "input.keypad" );
			CircuitSystem.Step( 0 );

			var walks = CircuitSystem.State().PinWalks;
			Wire( check, source, "Text", free, "A" );
			check.Equal( null, CircuitWiring.Unlink( Connection.Local, free, "A" ), "cut" );
			CircuitSystem.Step( 0 );
			check.Equal( walks, CircuitSystem.State().PinWalks, "nothing is walked for parts that feed no PIN" );

			Wire( check, join, "Out", pad, "PIN" );
			CircuitSystem.Step( 0 );
			check.True( join.FeedsPin && join.MayEditSettings( Connection.Local ), "the owner still edits it" );
			// The owner's wired setting: a value into an input of a part that feeds a PIN.
			Wire( check, source, "Text", join, "A" );
			CircuitSystem.Step( 0 );
			check.True( join.IsWired( "A" ) && source.FeedsPin, "the owner wires into it, and the source is marked" );

			// Pasting a blueprint and loading a save set a part's properties this way; the sheet's edit applies
			// them the same way on the host.
			join.DeserializeImmediately( new JsonObject { ["BValue"] = "42" } );
			check.Equal( "42", join.BValue, "a load sets a part that feeds a PIN" );
			check.True( CircuitWireSettings.Accepts( join, "{\"BValue\":\"43\"}" ), "our sheet's change is accepted" );
			join.BValue = "43";
			check.Equal( "43", join.BValue, "and set" );

			var other = Own( rig, "input.constant" );
			CircuitSystem.Step( 0 );
			var made = CircuitWiring.Link( new CircuitLinkRequest
				{ Caller = Connection.Local, Source = other, Output = "Text", Target = join, Input = "A", Group = 9400 } );
			check.Equal( null, made.Reason, "the owner replaces a wire behind the PIN" );
			var token = CircuitSystem.State().UndoTokens.TokenFor( Connection.Local.Id, 9400 );
			check.True( token is not null && token.RemoveWires() == 1, "and undoes it" );
			CircuitSystem.Flush();
			// Undo of a single wire takes that wire off and nothing else, as CircuitRouteActionTests has it.
			check.True( !join.IsWired( "A" ), "only the new wire goes" );
			Wire( check, source, "Text", join, "A" );
			CircuitSystem.Step( 0 );
			check.True( source.FeedsPin && !other.FeedsPin, "and what is wired in now is what feeds the PIN" );

			check.Equal( null, CircuitWiring.Unlink( Connection.Local, pad, "PIN" ), "the PIN's wire goes" );
			CircuitSystem.Step( 0 );
			check.True( !join.FeedsPin && !source.FeedsPin, "and no part feeds a PIN" );
			Owned( check, rig );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	// Having an owner is remembered from the first tick, without a wire or an edit.
	static void Owned( CircuitCheck check, CircuitTestRig rig )
	{
		var placed = rig.Spawn( "gate.string_concat" );
		var never = rig.Spawn( "gate.string_concat" );
		Ownable.Set( placed.GameObject, Connection.Local );
		CircuitSystem.Step( 0 );
		check.True( placed.HadOwner && !never.HadOwner, "placed: owned from the next tick, and not without an owner" );

		// A paste and a load make the object first, then its owner, and enable it last.
		var pasted = rig.Spawn( "gate.string_concat" );
		pasted.GameObject.Enabled = false;
		Ownable.Set( pasted.GameObject, Connection.Local );
		pasted.GameObject.Enabled = true;
		check.True( pasted.HadOwner, "pasted: at once" );

		// Handed over long after it was made, while it feeds a PIN.
		var pad = rig.Spawn( "input.keypad" );
		Wire( check, never, "Out", pad, "PIN" );
		CircuitSystem.Step( 0 );
		check.True( never.FeedsPin && !never.HadOwner && !pad.HadOwner, "still nobody's" );
		Ownable.Set( never.GameObject, Connection.Local );
		Ownable.Set( pad.GameObject, Connection.Local );
		CircuitSystem.Step( 0 );
		check.True( never.HadOwner && pad.HadOwner, "handed over: from the next tick" );
		check.True( !CircuitSystem.State().PinUnowned.Contains( never ), "and no longer looked at" );
	}

	static CircuitComponent Own( CircuitTestRig rig, string id )
	{
		var part = rig.Spawn( id );
		Ownable.Set( part.GameObject, Connection.Local );
		return part;
	}

	static void Wire( CircuitCheck check, CircuitComponent source, string output, CircuitComponent target, string input ) =>
		check.Equal( null, CircuitWiring.Link( new CircuitLinkRequest
			{ Caller = Connection.Local, Source = source, Output = output, Target = target, Input = input } ).Reason, output + " to " + input );
}
