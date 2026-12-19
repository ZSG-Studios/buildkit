/// <summary>
/// String: Out = the number written in A ("1.5", "-3"), or 0 when A isn't a number. Valid is on
/// when it was. Out and Valid are also Sandbox signal outputs.
/// </summary>
[Title( "#circuit.gate.string_to_number" ), Icon( "pin" )]
public sealed class CircuitStringToNumberGate : CircuitComponent
{
	/// <summary>
	/// The number, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	/// <summary>
	/// Whether A was a number, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Valid { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.String );
		ports.Output( "Out", CircuitType.Number, native: true );
		ports.Output( "Valid", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		if ( id == "Valid" ) return Valid;
		return null;
	}

	protected override void Evaluate()
	{
		var valid = double.TryParse( Text( "A" ).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number )
			&& double.IsFinite( number );

		Set( "Out", valid ? number : 0.0 );
		Set( "Valid", valid );
	}
}
