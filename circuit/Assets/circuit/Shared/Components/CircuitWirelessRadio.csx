/// <summary>
/// Comms: sends its A–D inputs to every other radio on the same channel and shows theirs on
/// OutA–OutD, without wires. Radios only hear their owner's radios, unless "Shared with everyone"
/// is on, which puts them on the public channel of that number instead. All ports are also
/// Sandbox signal ports.
/// </summary>
[Title( "#circuit.component.radio" ), Icon( "settings_input_antenna" )]
public sealed class CircuitWirelessRadio : CircuitChannelComponent
{
	/// <summary>
	/// The slots a radio carries.
	/// </summary>
	public static readonly string[] Slots = { "A", "B", "C", "D" };

	int channel = 1;
	bool shared;
	readonly Dictionary<string, CircuitValue> sent = new();

	/// <summary>
	/// The channel number (1–9999).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.channel" ), Range( 1, 9999 )]
	public int Channel
	{
		get => channel;
		set
		{
			channel = Math.Clamp( value, 1, 9999 );
			Refresh();
		}
	}

	/// <summary>
	/// Whether it talks on the public channel (everyone's radios) instead of its owner's.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.public" )]
	public bool Shared
	{
		get => shared;
		set
		{
			shared = value;
			Refresh();
		}
	}

	[SignalInput] public float A { get => (float)Number( "A" ); set => Receive( "A", value ); }
	[SignalInput] public float B { get => (float)Number( "B" ); set => Receive( "B", value ); }
	[SignalInput] public float C { get => (float)Number( "C" ); set => Receive( "C", value ); }
	[SignalInput] public float D { get => (float)Number( "D" ); set => Receive( "D", value ); }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutA { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutB { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutC { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutD { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		foreach ( var slot in Slots ) ports.Input( slot, CircuitType.Number );
		foreach ( var slot in Slots ) ports.Output( "Out" + slot, CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		switch ( id )
		{
			case "OutA": return OutA;
			case "OutB": return OutB;
			case "OutC": return OutC;
			case "OutD": return OutD;
			default: return null;
		}
	}

	protected override string ChannelName() => "radio:" + Scope( Owner, Shared ) + ":" + Channel;

	protected override void Evaluate()
	{
		Tune();
		foreach ( var slot in Slots )
		{
			// Only what changed since it last sent (nothing counts as 0), so tuning in doesn't
			// talk over a value another radio is sending on a slot this one never used.
			var value = Input( slot );
			var last = sent.TryGetValue( slot, out var previous ) ? previous : CircuitValue.Of( 0.0 );
			if ( last.Same( value ) ) continue;

			sent[slot] = value;
			Transmit( slot, value );
		}
	}

	public override void Hear( string channel, string slot, CircuitValue value )
	{
		if ( System.Array.IndexOf( Slots, slot ) < 0 ) return;

		Set( "Out" + slot, value );
	}

	protected override void Retuned()
	{
		sent.Clear();
		foreach ( var slot in Slots ) Set( "Out" + slot, 0.0 );
	}

	protected override void Think( float delta )
	{
		var before = Joined;
		base.Think( delta );
		if ( Joined != before ) Refresh();
	}
}
