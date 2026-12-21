/// <summary>Use real host links for inference in both directions and feed permissions.</summary>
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
			check.True( first.Binding == 0 && second.Binding == 0, "controls cannot bind" );
			check.True( rig.Wire( first, "Out", second, "B" ) is not null && first.Binding == 0 &&
				second.Binding == 0 && !second.IsWired( "B" ), "unresolved pair refuses without mutation" );
			check.True( rig.Wire( dial, "Text", first, "Then" ) is null, "string data binds If" );
			dial.Message = "linked";
			rig.Run( 1, 0 );
			first.Then = 12f;
			check.Equal( "linked", first.Input( "Then" ).Text, "native analog setter cannot overwrite typed data" );
			var original = first.WireInto( "Then" );
			check.True( rig.Wire( dial, "Out", first, "Then" ) is not null && first.WireInto( "Then" ) == original,
				"incompatible replacement preserves original" );
			check.True( rig.Wire( first, "Out", second, "B" ) is null && second.Output( "Out" ).Type == CircuitType.String,
				"concrete selector binds unresolved peer" );
			CircuitWiring.Unlink( Connection.Local, first, "Then" );
			check.True( first.Output( "Out" ).Type == CircuitType.String, "output wire retains inference" );
			CircuitWiring.Unlink( Connection.Local, second, "B" );
			check.True( first.Binding == 0 && second.Binding == 0 && first.IsWired( "Condition" ) &&
				second.IsWired( "Index" ), "last data disconnect resets both with controls intact" );
			first.Else = 0f;
			check.True( !first.Ports.FindOutput( "Out" ).Auto && first.Output( "Out" ).Type == CircuitType.Number,
				"first numeric native delivery binds even at zero" );

			var values = new[] { CircuitValue.Of( 7.5 ), CircuitValue.Of( true ), CircuitValue.Of( "text" ),
				CircuitValue.Of( new Vector3( 3, 4, 5 ) ), CircuitValue.Of( new Angles( 15, 20, 35 ) ),
				CircuitValue.Of( dial.GameObject ), CircuitValue.ArrayOf( new[] { CircuitValue.Of( 3.0 ) } ),
				CircuitValue.TableOf( new Dictionary<string, CircuitValue> { ["entry"] = CircuitValue.Of( "table" ) } ) };
			foreach ( var value in values )
			{
				var source = (CircuitIfGate)rig.Spawn( "gate.if" );
				var select = (CircuitSelectGate)rig.Spawn( "gate.select" );
				source.Bind( value.Type );
				rig.Feed( source, "Else", value );
				check.True( rig.Wire( source, "Out", select, "D" ) is null, "data link " + value.Type );
				rig.Feed( select, "Index", 3.6 );
				check.True( source.Output( "Out" ).Same( value ) && select.Output( "Out" ).Same( value ), "forward " + value.Type );
				rig.Feed( select, "Index", 5.0 );
				check.True( select.Output( "Out" ).Same( CircuitValue.Default( value.Type ) ), "typed default " + value.Type );
			}

			var screen = (CircuitMonitor)rig.Spawn( "display.monitor" );
			var one = (CircuitFeedCamera)rig.Spawn( "display.camera" );
			var two = (CircuitFeedCamera)rig.Spawn( "display.camera" );
			Ownable.Set( screen.GameObject, Connection.Local );
			Ownable.Set( one.GameObject, Connection.Local );
			one.RunEvaluate();
			two.RunEvaluate();
			check.True( rig.Wire( second, "Out", screen, "Camera" ) is null &&
				second.Ports.FindInput( "A" ).Type == CircuitType.Entity, "video destination binds first" );
			check.True( rig.Wire( one, "Camera", second, "A" ) is null && rig.Wire( two, "Camera", second, "B" ) is null,
				"two camera references" );
			dial.Value = 1;
			rig.Run( 1, 0 );
			check.True( screen.ViewFor( Connection.Local ) == one && screen.ViewFor( null ) is null, "viewer authorization retained" );
			dial.Value = 2;
			rig.Run( 1, 0 );
			check.Equal( Guid.Empty, screen.FeedId, "unowned selected camera refused" );
			Ownable.Set( two.GameObject, Connection.Local );
			dial.Value = 1;
			rig.Run( 1, 0 );
			dial.Value = 2;
			rig.Run( 1, 0 );
			check.True( screen.ViewFor( Connection.Local ) == two, "authorized switch to second camera" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
