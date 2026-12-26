/// <summary>
/// The connection table of item 103, written out apart from the code under test: which kind pairs
/// are refused and why, a sample value of every kind, and what each sample must become.
/// </summary>
public static class CircuitConnectRules
{
	public static readonly CircuitType[] Kinds =
	{
		CircuitType.Number, CircuitType.Bool, CircuitType.String, CircuitType.Vector,
		CircuitType.Angle, CircuitType.Entity, CircuitType.Array, CircuitType.Table
	};

	public static readonly Vector3 Place = new( 100, 200, 50 );

	public const string ObjectName = "connect_sample";

	/// <summary>
	/// The whole list of refusals. Null: the pair connects.
	/// </summary>
	public static string Refused( CircuitType from, CircuitType to )
	{
		if ( from == to || to == CircuitType.Bool || to == CircuitType.String ) return null;
		if ( from == CircuitType.Table ) return "a table is only on, off or text";
		if ( to == CircuitType.Table ) return "nothing but a table makes a table";
		if ( to == CircuitType.Entity && from != CircuitType.Array ) return "only an object, or a list of them, names an object";
		if ( from == CircuitType.String && (to == CircuitType.Vector || to == CircuitType.Angle) ) return "a text is no place or heading";
		return null;
	}

	/// <summary>The phrase a refused pair is answered with: it names what would fit.</summary>
	public static string Phrase( CircuitType from, CircuitType to ) =>
		from == CircuitType.Table ? "circuit.refuse.table_gives" : to == CircuitType.Table ? "circuit.refuse.needs_table"
		: to == CircuitType.Entity ? "circuit.refuse.needs_object" : "circuit.refuse.needs_place";

	/// <summary>A value of <paramref name="kind"/> that counts as on. Objects and lists hold <paramref name="thing"/>.</summary>
	public static CircuitValue Sample( CircuitType kind, GameObject thing )
	{
		switch ( kind )
		{
			case CircuitType.Number: return CircuitValue.Of( 7.5 );
			case CircuitType.Bool: return CircuitValue.Of( true );
			case CircuitType.String: return CircuitValue.Of( "12.5" );
			case CircuitType.Vector: return CircuitValue.Of( new Vector3( 3, 4, 0 ) );
			case CircuitType.Angle: return CircuitValue.Of( new Angles( 0, 90, 0 ) );
			case CircuitType.Entity: return CircuitValue.Of( thing );
			case CircuitType.Array: return CircuitValue.ArrayOf( new[] { CircuitValue.Of( thing ) } );
			default: return CircuitValue.TableOf( new Dictionary<string, CircuitValue> { ["a"] = CircuitValue.Of( 1.0 ) } );
		}
	}

	/// <summary>The object every sample points at.</summary>
	public static GameObject Thing( CircuitTestRig rig )
	{
		var thing = rig.Object( ObjectName, Place );
		thing.WorldRotation = Rotation.FromYaw( 90 );
		return thing;
	}

	/// <summary>
	/// Null when <paramref name="actual"/> is what the sample of <paramref name="from"/> must become
	/// as kind <paramref name="to"/>, else what is wrong. Only for pairs <see cref="Refused"/> lets through.
	/// </summary>
	public static string Wrong( CircuitType from, CircuitType to, CircuitValue actual, GameObject thing )
	{
		if ( actual is null ) return "no value";
		if ( actual.Type != to ) return $"kind {actual.Type}, wanted {to}";
		var sample = Sample( from, thing );
		if ( from == to ) return actual.Same( sample ) ? null : "changed";

		switch ( to )
		{
			case CircuitType.Bool:
				return actual.Number == 1 ? null : "off";

			case CircuitType.String:
				if ( from == CircuitType.Number ) return actual.Text.Contains( "7" ) && actual.Text.Contains( "5" ) ? null : $"text '{actual.Text}'";
				if ( from == CircuitType.Entity || from == CircuitType.Array ) return actual.Text == ObjectName ? null : $"text '{actual.Text}'";
				return actual.Text.Length > 0 ? null : "empty text";

			case CircuitType.Number:
				var number = from == CircuitType.Bool ? 1 : from == CircuitType.String ? 12.5 : from == CircuitType.Vector ? 5
					: from == CircuitType.Angle ? 90 : from == CircuitType.Number ? 7.5 : 1;
				return Math.Abs( actual.Number - number ) < 0.01 ? null : $"{actual.Number}, wanted {number}";

			case CircuitType.Vector:
				var vector = from == CircuitType.Number ? Vector3.One * 7.5f : from == CircuitType.Bool ? Vector3.One
					: from == CircuitType.Angle ? new Angles( 0, 90, 0 ).Forward : Place;
				return actual.Vector.Distance( vector ) < 0.05f ? null : $"{actual.Vector}, wanted {vector}";

			case CircuitType.Angle:
				var angle = from == CircuitType.Number ? new Angles( 0, 7.5f, 0 ) : from == CircuitType.Bool ? new Angles( 0, 1, 0 )
					: from == CircuitType.Vector ? Rotation.LookAt( new Vector3( 3, 4, 0 ) ).Angles() : new Angles( 0, 90, 0 );
				return actual.Angle.Forward.Distance( angle.Forward ) < 0.01f ? null : $"{actual.Angle}, wanted {angle}";

			case CircuitType.Entity:
				return actual.Entity == thing ? null : "not the object in the list";

			case CircuitType.Array:
				return actual.Items.Count == 1 && actual.Items[0].Same( sample ) ? null : $"a list of {actual.Items.Count}, wanted the value alone";

			default:
				return "nothing converts into a table";
		}
	}

	/// <summary>At most 25 lines, so a broken rule doesn't print thousands.</summary>
	public static void Report( CircuitCheck check, List<string> failures, int tried, string what )
	{
		if ( failures.Count == 0 ) return;
		check.True( false, $"{what}: {failures.Count} of {tried} wrong: {string.Join( " | ", failures.Take( 25 ) )}" );
	}
}

/// <summary>A part with one output and one input of every kind, and one of each that takes any value.</summary>
public sealed class CircuitConnectProbe : CircuitComponent
{
	protected override void DefinePorts( CircuitPorts ports )
	{
		foreach ( var kind in CircuitConnectRules.Kinds )
		{
			ports.Output( "O" + kind, kind );
			ports.Input( "I" + kind, kind );
		}

		ports.Any( "AnyOut", false );
		ports.Any( "AnyIn", true );
	}

	/// <summary>Sets an output the way a part does, so it travels down the wires.</summary>
	public void Say( string id, CircuitValue value ) => Set( id, value );

	public static CircuitConnectProbe Make( CircuitTestRig rig ) => rig.Object( "circuit_connect_probe" ).AddComponent<CircuitConnectProbe>();
}
