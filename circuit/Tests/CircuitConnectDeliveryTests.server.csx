/// <summary>
/// Real wires: every output of every catalogue part into a probe input of every kind it fits,
/// every kind into every input of every part, and the value that arrives. Also a wire that reads
/// where an object is, which has to follow it.
/// </summary>
public static class CircuitConnectDeliveryTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var policy = CircuitPolicy.Current();
		try
		{
			CircuitLimits.Reset();
			policy.LinksPerSecond = 0;
			policy.MaxWiresPerPlayer = 0;
			Parts( check );
			Live( check );
		}
		finally
		{
			policy.Reset();
			CircuitLimits.Reset();
		}

		return check.Result();
	}

	static void Parts( CircuitCheck check )
	{
		var failures = new List<string>();
		var tried = 0;
		foreach ( var entry in CircuitCatalog.All().Where( x => !x.IsExtension ) )
		{
			var rig = new CircuitTestRig();
			try
			{
				var thing = CircuitConnectRules.Thing( rig );
				var sink = CircuitConnectProbe.Make( rig );
				var feed = CircuitConnectProbe.Make( rig );

				var source = rig.Spawn( entry.Id );
				foreach ( var output in source.Ports.Outputs.ToList() )
				{
					if ( output.Auto ) continue;
					var from = output.Any ? CircuitType.Number : output.Type;
					output.Value = CircuitConnectRules.Sample( from, thing );
					foreach ( var to in CircuitConnectRules.Kinds )
					{
						if ( CircuitConnectRules.Refused( from, to ) is not null ) continue;
						tried++;
						var reason = rig.Wire( source, output.Id, sink, "I" + to );
						var wrong = reason ?? CircuitConnectRules.Wrong( from, to, sink.Input( "I" + to ), thing );
						if ( wrong is not null ) failures.Add( $"{entry.Id}.{output.Id}({from}) > {to}: {wrong}" );
					}
				}

				var target = rig.Spawn( entry.Id );
				foreach ( var id in target.Ports.Inputs.Select( x => x.Id ).ToList() )
				{
					var input = target.Ports.FindInput( id );
					if ( input is null ) continue;
					var any = input.Any;
					var automatic = input.Auto;
					var to = any ? CircuitType.Number : input.Type;
					foreach ( var from in CircuitConnectRules.Kinds )
					{
						// An adaptable port settles on its first kind; one kind shows it takes a wire.
						if ( automatic && from != CircuitType.Number ) continue;
						if ( !any && !automatic && CircuitConnectRules.Refused( from, to ) is not null ) continue;
						tried++;
						feed.Ports.FindOutput( "O" + from ).Value = CircuitConnectRules.Sample( from, thing );
						var reason = rig.Wire( feed, "O" + from, target, id );
						var wrong = reason ?? CircuitConnectRules.Wrong( from, any || automatic ? from : to, target.Input( id ), thing );
						if ( wrong is not null ) failures.Add( $"{from} > {entry.Id}.{id}({(any ? "any" : to.ToString())}): {wrong}" );
					}
				}
			}
			catch ( Exception e )
			{
				failures.Add( $"{entry.Id} threw {e.Message}" );
			}
			finally
			{
				rig.Dispose();
			}
		}

		CircuitConnectRules.Report( check, failures, tried, "wires" );
	}

	// Where an object is, sent to a part, must follow the object without anything else changing.
	static void Live( CircuitCheck check )
	{
		var rig = new CircuitTestRig();
		try
		{
			rig.DriveClock( 0.5 );
			var thing = CircuitConnectRules.Thing( rig );
			var feed = CircuitConnectProbe.Make( rig );
			var sink = CircuitConnectProbe.Make( rig );
			feed.Ports.FindOutput( "OEntity" ).Value = CircuitValue.Of( thing );
			check.Equal( null, rig.Wire( feed, "OEntity", sink, "IVector" ), "object into a position" );
			check.Equal( null, rig.Wire( feed, "OEntity", sink, "IAngle" ), "object into a heading" );

			thing.WorldPosition = CircuitConnectRules.Place + new Vector3( 500, 0, 0 );
			thing.WorldRotation = Rotation.FromYaw( 180 );
			rig.Run( 30, 0.05f );
			check.Near( thing.WorldPosition, sink.Input( "IVector" ).Vector, 1, "the position follows the object" );
			check.Near( 180, MathF.Abs( sink.Input( "IAngle" ).Angle.yaw ), 1, "the heading follows the object" );

			// One whole pass fits a tick on this clock; the pass that may still be going on ends first.
			rig.DriveClock( 0.001 );
			rig.Run( 1, 0 );
			// Destroy() removes the object at the start of the next frame, and this test stays in one frame.
			thing.DestroyImmediate();
			rig.Run( 1, 0.05f );
			check.Near( Vector3.Zero, sink.Input( "IVector" ).Vector, 0.001f, "a removed object leaves no position in the next tick" );
			check.Near( 0, sink.Input( "IAngle" ).Angle.yaw, 0.001f, "and no heading" );
		}
		finally
		{
			rig.Dispose();
		}
	}
}
