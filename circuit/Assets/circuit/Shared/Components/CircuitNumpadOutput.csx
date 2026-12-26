/// <summary>
/// Input: presses a numpad key for its owner while On is on, so every numpad input of theirs on
/// that key turns on, wherever it is. The press lifts when On turns off or the output goes away.
/// </summary>
[Title( "#circuit.component.numpad_output" ), Icon( "keyboard" )]
public sealed class CircuitNumpadOutput : CircuitChannelComponent
{
	/// <summary>
	/// The channel slot a numpad key's state travels in.
	/// </summary>
	public const string Slot = "On";

	int pad;

	/// <summary>
	/// The numpad key (0–9) it presses.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.pad" ), Range( 0, 9 )]
	public int Pad
	{
		get => pad;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			pad = Math.Clamp( value, 0, 9 );
			Refresh();
		}
	}

	/// <summary>
	/// Presses the key while on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool On { get => Bool( "On" ); set => Receive( "On", value ); }

	/// <summary>
	/// The channel of <paramref name="owner"/>'s numpad key <paramref name="pad"/>.
	/// </summary>
	public static string ChannelFor( Connection owner, int pad ) => "numpad:" + Scope( owner, false ) + ":" + Math.Clamp( pad, 0, 9 );

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "On", CircuitType.Bool );
		ports.Output( "Active", CircuitType.Bool );
	}

	protected override string ChannelName() => ChannelFor( Owner, Pad );

	protected override void Evaluate()
	{
		Transmit( Slot, CircuitValue.Of( Bool( "On" ) ) );
		Set( "Active", Bool( "On" ) );
	}
}
