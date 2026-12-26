/// <summary>
/// What one gate input holds with nothing wired to it, as typed in a setting. Empty changes nothing,
/// so a saved gate behaves as before. A wire, Circuit's or a stock Sandbox one, wins over it.
/// </summary>
public sealed class CircuitTypedInput
{
	bool fed;
	CircuitValue parsed;

	/// <summary>The typed text, or empty.</summary>
	public string Text { get; private set; } = "";

	/// <summary>Takes a new setting. True when it differs, so the gate should evaluate again.</summary>
	public bool Type( CircuitComponent gate, string id, string text )
	{
		text = CircuitValue.Of( text ?? "" ).Text;
		if ( text == Text ) return false;

		Text = text;
		parsed = null;
		// Drop what the last setting left on the port.
		if ( Networking.IsHost && !fed && !gate.IsWired( id ) && gate.Ports.FindInput( id ) is { } port ) gate.Accept( id, port.Empty );
		return true;
	}

	/// <summary>A stock Sandbox wire delivers here. True the first time.</summary>
	public bool Fed()
	{
		if ( fed ) return false;
		fed = true;
		return true;
	}

	/// <summary>Puts the typed value on the unwired port, before the gate reads it.</summary>
	public void Apply( CircuitComponent gate, string id )
	{
		if ( fed || Text.Length == 0 || gate.IsWired( id ) || gate.Ports.FindInput( id ) is not { } port ) return;

		parsed ??= Read( port, Text );
		if ( parsed is not null ) gate.Accept( id, parsed );
	}

	// Text that is no number leaves a number input alone.
	static CircuitValue Read( CircuitPort port, string text )
	{
		if ( port.Any ) return CircuitChoiceGate.Parse( text );
		if ( port.Type == CircuitType.String ) return CircuitValue.Of( text );
		if ( port.Type == CircuitType.Vector ) return ReadVector( text );
		return double.TryParse( text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number ) && double.IsFinite( number )
			? CircuitValue.Of( number ) : null;
	}

	// Three numbers, such as "0, 0, 100".
	static CircuitValue ReadVector( string text )
	{
		var parts = text.Split( new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries );
		if ( parts.Length != 3 ) return null;

		var axes = new float[3];
		for ( var i = 0; i < 3; i++ )
			if ( !float.TryParse( parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out axes[i] ) ) return null;

		return CircuitValue.Of( new Vector3( axes[0], axes[1], axes[2] ) );
	}

	/// <summary>Whether <paramref name="property"/> of a gate is the typed value of one of its inputs ("AValue" for A).</summary>
	public static bool Owns( CircuitComponent part, string property )
	{
		if ( property is null || !property.EndsWith( "Value", StringComparison.Ordinal ) ) return false;
		if ( part is not (CircuitBinaryNumberGate or CircuitCompareGate or CircuitClampGate or CircuitVectorScaleGate or
			CircuitVectorComposeGate or CircuitAngleComposeGate or CircuitStringConcatGate or CircuitStringEqualGate or
			CircuitStringFindGate or CircuitStringReplaceGate or CircuitStringSubstringGate) ) return false;
		return part.Ports.FindInput( property.Substring( 0, property.Length - 5 ) ) is not null;
	}
}
