/// <summary>
/// What If and Select share: each choice passes on as the value it is, whatever was wired first, and
/// the input that receives it converts it. A choice with nothing wired gives the value typed in its
/// setting; with that empty too it gives nothing of the kind the other choices are, so an If with
/// only a text in Then shows no text while off.
/// </summary>
[Hide]
public class CircuitChoiceGate : CircuitComponent
{
	// Choices a stock Sandbox wire has delivered to: that wire counts, not the typed value.
	readonly HashSet<string> fed = new();

	/// <summary>The data inputs, in order.</summary>
	protected virtual string[] Choices => System.Array.Empty<string>();

	/// <summary>The value typed for a choice, or empty.</summary>
	protected virtual string Typed( string choice ) => "";

	/// <summary>Declares the choices and Out.</summary>
	protected void DefineChoices( CircuitPorts ports )
	{
		foreach ( var choice in Choices ) ports.Any( choice, true );
		ports.Any( "Out", false, native: true );
	}

	/// <summary>
	/// A stock Sandbox wire delivered a number to a choice. It repeats every tick, so it never writes
	/// over a text or another kind that a Circuit wire holds there.
	/// </summary>
	protected void FromSandbox( string choice, float value )
	{
		if ( !Networking.IsHost ) return;
		if ( IsWired( choice ) && Ports.FindInput( choice ) is { } port && !CircuitTypes.IsNative( port.Value.Type ) ) return;

		var first = fed.Add( choice );
		Receive( choice, value );
		if ( first ) Refresh();
	}

	/// <summary>
	/// A typed setting as a value: a number, on or off (also true or false), else the text itself.
	/// Null when nothing is typed.
	/// </summary>
	public static CircuitValue Parse( string text )
	{
		if ( string.IsNullOrEmpty( text ) ) return null;

		var word = text.Trim().ToLowerInvariant();
		if ( word == "on" || word == "true" ) return CircuitValue.Of( true );
		if ( word == "off" || word == "false" ) return CircuitValue.Of( false );
		if ( double.TryParse( word, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number ) && double.IsFinite( number ) )
			return CircuitValue.Of( number );

		return CircuitValue.Of( text );
	}

	/// <summary>
	/// Whether a value reads as yes: a number that isn't 0 (negative too), a player or object, and
	/// text that isn't empty, "0", "off", "no" or "false".
	/// </summary>
	public static bool Yes( CircuitValue value )
	{
		if ( value is null ) return false;
		if ( value.Type != CircuitType.String ) return value.IsOn;

		var word = value.Text.Trim().ToLowerInvariant();
		if ( word.Length == 0 || word == "off" || word == "no" || word == "false" ) return false;

		return !double.TryParse( word, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number ) || number != 0;
	}

	// What a choice holds of its own: wired, sent by Sandbox or typed. Null when none of those.
	CircuitValue Given( string choice )
	{
		var port = Ports.FindInput( choice );
		if ( port is null ) return null;
		if ( IsWired( choice ) || fed.Contains( choice ) ) return port.Value;
		if ( Parse( Typed( choice ) ) is { } typed ) return typed;

		// A value put in directly, as a chip does, counts too; the untouched 0 does not.
		return port.Value.Type == CircuitType.Number && port.Value.Number == 0 ? null : port.Value;
	}

	/// <summary>Puts the picked choice on Out; null picks none.</summary>
	protected void Pass( string choice )
	{
		var value = choice is null ? null : Given( choice );
		if ( value is null )
		{
			var kind = CircuitType.Number;
			foreach ( var other in Choices )
			{
				if ( Given( other ) is not { } given ) continue;
				kind = given.Type;
				break;
			}

			value = CircuitValue.Default( kind );
		}

		Set( "Out", value );
	}
}
