/// <summary>
/// Display: shows the Text input, or with nothing there, the Value input as a number.
/// </summary>
[Title( "#circuit.component.text_screen" ), Icon( "text_fields" )]
public sealed class CircuitTextScreen : CircuitScreen
{
	/// <summary>
	/// The number shown while Text is empty, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Value { get => (float)Number( "Value" ); set => Receive( "Value", value ); }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Text", CircuitType.String );
		ports.Input( "Value", CircuitType.Number );
		DefineScreenPorts( ports );
	}

	protected override void Evaluate()
	{
		ReadScreenSettings();
		var text = Text( "Text" );
		Show( text.Length > 0 ? text : Input( "Value" ).ToString() );
	}
}
