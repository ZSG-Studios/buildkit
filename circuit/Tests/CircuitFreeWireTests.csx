/// <summary>Free connections through real host wires: what follows an object, who may know where a player is,
/// chains of gates, and several wires into one input of every kind.</summary>
public static class CircuitFreeWireTests
{
	static readonly Vector3 Far = new( -5200, 3100, 7400 );

	public static string Run()
	{
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null ) return "Free wire tests need a host.";
		var check = new CircuitCheck();
		var policy = CircuitPolicy.Current();
		var rate = policy.LinksPerSecond;
		var hidden = policy.Components.AllowHiddenPlayers;
		try
		{
			policy.LinksPerSecond = 0;
			Following( check );
			Chains( check );
			Combining( check );
			Hidden( check, policy.Components );
			Settings( check );
			Kinds( check );
		}
		finally
		{
			policy.LinksPerSecond = rate;
			policy.Components.AllowHiddenPlayers = hidden;
			CircuitLimits.Links().Clear();
		}
		return check.Result();
	}

	// If with nothing on Condition passes its Else input on: a source that can hold any kind.
	static CircuitIfGate Source( CircuitTestRig rig, CircuitValue value )
	{
		var gate = (CircuitIfGate)rig.Spawn( "gate.if", Far );
		rig.Feed( gate, "Else", value );
		return gate;
	}

	static bool Carries( CircuitComponent part, string output, CircuitType wanted )
	{
		var kind = part.CarriedKind( output );
		return kind.HasValue && kind.Value == wanted;
	}

	// Clients can't see values, so the host tells them the kind an open output carries.
	static void Kinds( CircuitCheck check )
	{
		var rig = new CircuitTestRig();
		try
		{
			var gate = rig.Spawn( "gate.if", Far );
			CircuitSystem.Step( 1f );
			check.True( gate.OutputKinds == "" && !gate.CarriedKind( "Out" ).HasValue, "no value yet, no kind: " + gate.OutputKinds );
			check.True( !gate.CarriedKind( "Nope" ).HasValue, "no such output" );
			foreach ( var value in new[] { CircuitValue.Of( 5.0 ), CircuitValue.Of( "text" ), CircuitValue.Of( Vector3.Up ), CircuitValue.Of( true ), CircuitValue.Of( 0.0 ) } )
			{
				rig.Feed( gate, "Else", value );
				CircuitSystem.Step( 1f );
				check.Equal( "Out=" + (int)value.Type, gate.OutputKinds, $"{value.Type} is sent" );
				check.True( Carries( gate, "Out", value.Type ), $"{value.Type} is read" );
			}

			// The first change goes out at once, then the part waits and sends only the latest kind.
			CircuitSystem.Step( 1f );
			rig.Feed( gate, "Else", CircuitValue.Of( "one" ) );
			CircuitSystem.Step( 0 );
			check.True( Carries( gate, "Out", CircuitType.String ), "a change goes out with the next tick" );
			for ( var i = 0; i < 6; i++ )
			{
				rig.Feed( gate, "Else", i % 2 == 0 ? CircuitValue.Of( true ) : CircuitValue.Of( Vector3.Up ) );
				CircuitSystem.Step( 0.01f );
				check.True( Carries( gate, "Out", CircuitType.String ), $"flicker {i} waits" );
			}
			CircuitSystem.Step( (float)CircuitKindSync.Seconds );
			check.True( Carries( gate, "Out", CircuitType.Vector ), "then the latest kind goes out" );

			var source = rig.Spawn( "input.constant", Far );
			check.True( source.OutputKinds == "" && Carries( source, "Text", CircuitType.String ), "a fixed kind needs no text" );
			var second = rig.Spawn( "gate.if", Far );
			rig.Wire( source, "Text", second, "Else" );
			CircuitSystem.Step( 1f );
			check.True( Carries( second, "Out", CircuitType.String ), "through a wire" );
			second.OutputKinds = "";
			second.Enabled = false;
			second.Enabled = true;
			CircuitSystem.Step( 1f );
			check.True( Carries( second, "Out", CircuitType.String ), "a part that comes back, as in a loaded build" );
			CircuitWiring.Unlink( Connection.Local, second, "Else" );
			CircuitSystem.Step( 1f );
			check.True( !second.CarriedKind( "Out" ).HasValue, "no wire, no kind: " + second.OutputKinds );

			((CircuitConstant)source).Secret = true;
			rig.Wire( source, "Out", second, "Else" );
			CircuitSystem.Step( 1f );
			check.True( second.OutputKinds == "" && !second.CarriedKind( "Out" ).HasValue, "nothing for a Secret: " + second.OutputKinds );

			check.Equal( (int)CircuitType.Vector, CircuitOutputKinds.Find( "Item=1 Nearest=" + (int)CircuitType.Vector, "nearest" ), "one of several outputs" );
			foreach ( var bad in new[] { null, "", "Nearest", "Nearest=", "Nearest=9", "Nearest=x", "FarNearest=3" } )
				check.Equal( -1, CircuitOutputKinds.Find( bad, "Nearest" ), "a broken text has no kind: " + bad );
		}
		finally { rig.Dispose(); }
	}

	static string Join( CircuitTestRig rig, CircuitComponent from, CircuitComponent to, string input, int mode, string output = "Out" ) =>
		CircuitWiring.Link( new CircuitLinkRequest { Caller = Connection.Local, Source = from, Output = output,
			Target = to, Input = input, Combine = mode } ).Reason;

	static void Following( CircuitCheck check )
	{
		var rig = new CircuitTestRig();
		try
		{
			var thing = rig.Object( "circuit_free_thing", Far + Vector3.Up * 50 );
			var source = Source( rig, CircuitValue.Of( thing ) );
			var split = rig.Spawn( "gate.vector_split", Far );
			var input = split.Ports.Inputs[0].Id;
			var moving = CircuitSystem.State().Moving;
			check.Equal( null, rig.Wire( source, "Out", split, input ), "an object into a position" );
			check.True( split.Input( input ).Vector.Distance( thing.WorldPosition ) < 0.1f && moving.Contains( split ), "gives where it is and is followed" );

			var changes = 0;
			var last = split.Input( input ).Vector;
			for ( var i = 0; i < 50; i++ )
			{
				thing.WorldPosition += Vector3.Forward;
				CircuitSystem.Step( 0.02f );
				var now = split.Input( input ).Vector;
				if ( now != last ) changes++;
				last = now;
			}
			check.True( changes >= 10 && changes <= 20, $"followed at most 20 times in a second: {changes}" );

			CircuitWiring.Unlink( Connection.Local, split, input );
			rig.Run( 5, 0.02f );
			check.True( split.Input( input ).Vector == Vector3.Zero && !moving.Contains( split ), "unwired, it is no longer followed" );

			check.Equal( null, rig.Wire( source, "Out", split, input ), "wired again" );
			thing.DestroyImmediate();
			rig.Run( 5, 0.02f );
			check.True( split.Input( input ).Vector == Vector3.Zero && !moving.Contains( split ), "a removed object leaves no place behind" );
		}
		finally { rig.Dispose(); }
	}

	static void Chains( CircuitCheck check )
	{
		var rig = new CircuitTestRig();
		try
		{
			var gates = new List<CircuitComponent>();
			for ( var i = 0; i < 4; i++ ) gates.Add( rig.Spawn( "gate.if", Far ) );
			for ( var i = 0; i < 3; i++ )
				check.Equal( null, rig.Wire( gates[i], "Out", gates[i + 1], "Else" ), "gate " + i + " into the next" );
			check.Equal( null, rig.Wire( gates[3], "Out", gates[0], "Then" ), "and round in a loop" );
			var text = (CircuitConstant)rig.Spawn( "input.constant", Far );
			text.Message = "hello";
			check.Equal( null, rig.Wire( text, "Text", gates[0], "Else" ), "a text into the first" );
			rig.Run( 6, 0.02f );
			check.Equal( "hello", gates[3].Output( "Out" ).Text, "goes through all four" );
		}
		finally { rig.Dispose(); }
	}

	static void Combining( CircuitCheck check )
	{
		var rig = new CircuitTestRig();
		try
		{
			var screen = rig.Spawn( "display.text_screen", Far );
			check.Equal( null, Join( rig, Source( rig, CircuitValue.Of( "one" ) ), screen, "Text", 0 ), "a text" );
			check.Equal( null, Join( rig, Source( rig, CircuitValue.Of( 2.0 ) ), screen, "Text", CircuitCombine.Join ), "and a number" );
			check.Equal( "one 2", screen.Input( "Text" ).Text, "joined in wire order" );

			var split = rig.Spawn( "gate.vector_split", Far );
			var place = split.Ports.Inputs[0].Id;
			check.Equal( null, Join( rig, Source( rig, CircuitValue.Of( new Vector3( 1, 2, 3 ) ) ), split, place, 0 ), "a position" );
			check.Equal( null, Join( rig, Source( rig, CircuitValue.Of( new Vector3( 10, 0, 0 ) ) ), split, place, CircuitCombine.Sum ), "and an offset" );
			check.Equal( new Vector3( 11, 2, 3 ), split.Input( place ).Vector, "added up" );

			var near = rig.Object( "circuit_free_near", Far + Vector3.Forward * 40 );
			var away = rig.Object( "circuit_free_away", Far + Vector3.Forward * 400 );
			var monitor = rig.Spawn( "display.monitor", Far );
			check.Equal( null, Join( rig, Source( rig, CircuitValue.Of( away ) ), monitor, "Camera", 0 ), "an object" );
			check.Equal( null, Join( rig, Source( rig, CircuitValue.Of( near ) ), monitor, "Camera", CircuitCombine.Nearest ), "and a nearer one" );
			check.True( monitor.Input( "Camera" ).Entity == near, "the nearest wins" );
			near.WorldPosition = Far + Vector3.Forward * 900;
			rig.Run( 5, 0.02f );
			check.True( monitor.Input( "Camera" ).Entity == away, "and loses when it moves away" );
			check.Equal( "circuit.refuse.combine", Join( rig, Source( rig, CircuitValue.Of( near ) ), monitor, "Camera", CircuitCombine.Sum ), "objects have no sum" );
			for ( var mode = CircuitCombine.Any; mode <= CircuitCombine.Last; mode++ )
				check.True( CircuitCombine.Phrase( mode ).EndsWith( mode.ToString() ), "mode " + mode + " has a name" );

			var list = new CircuitPort( "L", CircuitType.Array, true, false );
			check.True( CircuitCombine.Valid( CircuitCombine.Append, list ) && CircuitCombine.Valid( CircuitCombine.First, list ) &&
				!CircuitCombine.Valid( CircuitCombine.Join, list ), "lists append" );
		}
		finally { rig.Dispose(); }
	}

	static void Hidden( CircuitCheck check, CircuitComponentLimits limits )
	{
		var player = Player.FindForConnection( Connection.Local );
		check.True( player.IsValid(), "the host has a player" );
		if ( !player.IsValid() ) return;
		var rig = new CircuitTestRig();
		try
		{
			limits.AllowHiddenPlayers = false;
			// Out of the finder's range, so nothing in the map decides the result.
			var source = Source( rig, CircuitValue.Of( player.GameObject ) );
			var split = rig.Spawn( "gate.vector_split", Far );
			var input = split.Ports.Inputs[0].Id;
			source.WorldPosition = split.WorldPosition = player.WorldPosition + Vector3.Up * 20000;
			check.Equal( null, rig.Wire( source, "Out", split, input ), "a player into a position" );
			check.True( split.Input( input ).Vector == Vector3.Zero, "gives nothing while no part can see them" );
			check.True( CircuitValue.Of( player.GameObject ).To( CircuitType.Vector ).Vector == Vector3.Zero, "and neither does a plain conversion" );
			var screen = rig.Spawn( "display.text_screen", Far );
			check.Equal( null, rig.Wire( source, "Out", screen, "Text" ), "a player into a text" );
			check.Equal( Connection.Local.DisplayName, screen.Input( "Text" ).Text, "still gives their name" );
			limits.AllowHiddenPlayers = true;
			rig.Run( 5, 0.02f );
			check.True( split.Input( input ).Vector.Distance( player.WorldPosition ) < 1f, "with hidden players allowed, it follows them" );
			limits.AllowHiddenPlayers = false;
			rig.Run( 5, 0.02f );
			check.True( split.Input( input ).Vector == Vector3.Zero, "and stops at once when that is withdrawn" );
		}
		finally { rig.Dispose(); }
	}

	static void Settings( CircuitCheck check )
	{
		var ports = new CircuitPorts();
		var any = ports.Any( "In", true );
		var setting = ports.Setting( "Range", CircuitType.Number );
		check.True( any.Any && any.Type == CircuitType.Number && any.Value.Number == 0 && setting.IsSetting && !any.IsSetting, "an empty port of any kind reads as 0" );
		any.Value = CircuitValue.Of( "x" );
		check.True( any.Type == CircuitType.String && any.Empty.Type == CircuitType.Number, "it has the kind of its value" );
		var batch = new CircuitPort( "In", CircuitType.Table, false, false );
		check.True( CircuitPort.Compatible( batch, any ), "and takes every kind" );
		check.True( !CircuitFilters.Passes( null, null ), "no filter lets nobody through" );

		var rig = new CircuitTestRig();
		try
		{
			var gate = (CircuitIfGate)rig.Spawn( "gate.if", Far );
			var zero = rig.Spawn( "input.constant", Far );
			gate.ElseValue = "5";
			rig.Run( 1, 0.02f );
			check.Equal( 5.0, CircuitTestRig.Number( gate ), "a typed value counts while nothing is wired" );
			check.Equal( null, rig.Wire( zero, "Out", gate, "Else" ), "a wire that carries 0" );
			rig.Run( 1, 0.02f );
			check.Equal( 0.0, CircuitTestRig.Number( gate ), "replaces it at once" );
			CircuitWiring.Unlink( Connection.Local, gate, "Else" );
			rig.Run( 1, 0.02f );
			check.Equal( 5.0, CircuitTestRig.Number( gate ), "and gives it back when removed" );
		}
		finally { rig.Dispose(); }
	}
}
