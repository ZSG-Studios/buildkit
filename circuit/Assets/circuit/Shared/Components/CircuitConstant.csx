/// <summary>
/// Input: a fixed number on Out and a fixed text on Text, both set in its settings. Out is also a
/// Sandbox signal output.
/// </summary>
[Title( "#circuit.component.constant" ), Icon( "pin" )]
public sealed class CircuitConstant : CircuitComponent
{
	float number;
	string message = "";

	/// <summary>
	/// The number on Out.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.value" )]
	public float Value
	{
		get => number;
		set
		{
			number = float.IsFinite( value ) ? value : 0;
			Refresh();
		}
	}

	/// <summary>
	/// The text on Text (cut to <see cref="CircuitValue.MaxTextLength"/>).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.text" )]
	public string Message
	{
		get => message;
		set
		{
			message = CircuitValue.Of( value ?? "" ).Text;
			Refresh();
		}
	}

	/// <summary>
	/// The number, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Output( "Out", CircuitType.Number, native: true );
		ports.Output( "Text", CircuitType.String );
	}

	protected override SignalOutput NativeOutput( string id ) => id == "Out" ? Out : null;

	protected override void Evaluate()
	{
		Set( "Out", (double)Value );
		Set( "Text", Message );
	}
}
