/// <summary>If and Select over real host links: every kind goes through, links between gates, and feed permissions.</summary>
public static class CircuitSelectionInferenceTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var first = (CircuitIfGate)rig.Spawn( "gate.if" );
			var second = (CircuitSelectGate)rig.Spawn( "gate.select" );
			var dial = (CircuitConstant)rig.Spawn( "input.constant" );
			check.True( rig.Wire( dial, "Out", first, "Condition" ) is null &&
				rig.Wire( dial, "Out", second, "Index" ) is null, "control-first links" );
			check.True( rig.Wire( first, "Out", second, "B" ) is null && second.IsWired( "B" ), "two gates with no value connect" );
			check.True( rig.Wire( second, "Out", first, "Else" ) is null, "even in a loop" );
			rig.Run( 4, 0 );
			CircuitWiring.Unlink( Connection.Local, first, "Else" );
			check.True( second.IsWired( "B" ) && first.IsWired( "Condition" ) && second.IsWired( "Index" ),
				"removing one wire leaves the others" );

			check.True( rig.Wire( dial, "Text", first, "Then" ) is null, "text into If" );
			dial.Message = "linked";
			dial.Value = 2;
			rig.Run( 4, 0 );
			check.Equal( "linked", second.Output( "Out" ).Text, "and it reaches the gate after it" );
			first.Then = 0f;
			check.Equal( "linked", first.Input( "Then" ).Text, "a late 0 from Sandbox doesn't overwrite the text" );
			first.Then = 12f;
			check.Equal( "linked", first.Input( "Then" ).Text, "nor does another number" );
			check.True( rig.Wire( dial, "Out", first, "Else" ) is null && first.Input( "Else" ).Type == CircuitType.Number,
				"a number beside a text stays a number" );
			CircuitWiring.Unlink( Connection.Local, first, "Else" );
			CircuitWiring.Unlink( Connection.Local, first, "Then" );
			check.True( second.IsWired( "B" ) && first.IsWired( "Condition" ) && second.IsWired( "Index" ),
				"removing the data wires leaves the controls and the link between the gates" );
			CircuitWiring.Unlink( Connection.Local, second, "B" );
			first.Else = 0f;
			check.True( first.Output( "Out" ).Type == CircuitType.Number, "a Sandbox 0 is a number" );

			var values = new[] { CircuitValue.Of( 7.5 ), CircuitValue.Of( true ), CircuitValue.Of( "text" ),
				CircuitValue.Of( new Vector3( 3, 4, 5 ) ), CircuitValue.Of( new Angles( 15, 20, 35 ) ),
				CircuitValue.Of( dial.GameObject ), CircuitValue.ArrayOf( new[] { CircuitValue.Of( 3.0 ) } ),
				CircuitValue.TableOf( new Dictionary<string, CircuitValue> { ["entry"] = CircuitValue.Of( "table" ) } ) };
			foreach ( var value in values )
			{
				var source = (CircuitIfGate)rig.Spawn( "gate.if" );
				var select = (CircuitSelectGate)rig.Spawn( "gate.select" );
				rig.Feed( source, "Else", value );
				check.True( rig.Wire( source, "Out", select, "D" ) is null, "data link " + value.Type );
				rig.Feed( select, "Index", 3.6 );
				check.True( source.Output( "Out" ).Same( value ) && select.Output( "Out" ).Same( value ), "forward " + value.Type );
			}

			SavedBinding( check, rig );

			var screen = (CircuitMonitor)rig.Spawn( "display.monitor" );
			var one = (CircuitFeedCamera)rig.Spawn( "display.camera" );
			var two = (CircuitFeedCamera)rig.Spawn( "display.camera" );
			Ownable.Set( screen.GameObject, Connection.Local );
			Ownable.Set( one.GameObject, Connection.Local );
			one.RunEvaluate();
			two.RunEvaluate();
			check.True( rig.Wire( second, "Out", screen, "Camera" ) is null, "video destination wired first" );
			check.True( rig.Wire( one, "Camera", second, "A" ) is null && rig.Wire( two, "Camera", second, "B" ) is null,
				"two camera references" );
			dial.Value = 1;
			rig.Run( 2, 0 );
			check.True( screen.ViewFor( Connection.Local ) == one && screen.ViewFor( null ) is null, "viewer authorization retained" );
			dial.Value = 2;
			rig.Run( 2, 0 );
			check.Equal( Guid.Empty, screen.FeedId, "unowned selected camera refused" );
			Ownable.Set( two.GameObject, Connection.Local );
			dial.Value = 1;
			rig.Run( 2, 0 );
			dial.Value = 2;
			rig.Run( 2, 0 );
			check.True( screen.ViewFor( Connection.Local ) == two, "authorized switch to second camera" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	// Gates saved before item 106 carry the kind they were fixed to. It is ignored on load.
	static void SavedBinding( CircuitCheck check, CircuitTestRig rig )
	{
		var old = (CircuitIfGate)rig.Spawn( "gate.if" );
		old.ElseValue = "5";
		var saved = old.GameObject.Serialize().AsObject();
		foreach ( var component in saved["Components"].AsArray() )
			component["Binding"] = System.Text.Json.Nodes.JsonValue.Create( 1 + (int)CircuitType.String );
		var text = saved.ToJsonString();
		old.GameObject.DestroyImmediate();
		var root = rig.Keep( new GameObject( false ) );
		root.Deserialize( System.Text.Json.Nodes.JsonNode.Parse( text ).AsObject() );
		root.Enabled = true;
		var loaded = root.Components.Get<CircuitIfGate>( FindMode.EverythingInSelf );
		check.True( loaded.IsValid() && loaded.ElseValue == "5", "a gate saved with a fixed kind loads" );
		if ( !loaded.IsValid() ) return;
		rig.Run( 2, 0 );
		check.Equal( 5.0, CircuitTestRig.Number( loaded ), "and is free of it" );
	}
}
