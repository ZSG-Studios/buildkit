/// <summary>
/// String: Out = A written as text, with up to Decimals digits after the point (0…10).
/// A is also a Sandbox signal input.
/// </summary>
[Title( "#circuit.gate.number_to_string" ), Icon( "text_fields" )]
public sealed class CircuitNumberToStringGate : CircuitComponent
{
	int decimals = 2;

	/// <summary>
	/// Most digits after the point (0…10).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.decimals" ), Range( 0, 10 )]
	public int Decimals
	{
		get => decimals;
		set { if ( MayEditSettings( Rpc.Caller ) ) decimals = Math.Clamp( value, 0, 10 ); }
	}

	/// <summary>
	/// The number, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float A { get => (float)Number( "A" ); set => Receive( "A", value ); }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.Number );
		ports.Output( "Out", CircuitType.String );
	}

	protected override void Evaluate()
	{
		var format = Decimals == 0 ? "0" : "0." + new string( '#', Decimals );
		Set( "Out", Number( "A" ).ToString( format, System.Globalization.CultureInfo.InvariantCulture ) );
	}
}
