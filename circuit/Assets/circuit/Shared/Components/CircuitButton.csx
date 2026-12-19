/// <summary>
/// Input: a button anyone can press with Use. Out is the "on" value while held (or, in toggle
/// mode, flips between on and off with each press), else the "off" value. Out is also a Sandbox
/// signal output.
/// </summary>
[Title( "#circuit.component.button" ), Icon( "smart_button" )]
public sealed class CircuitButton : CircuitComponent, Component.IPressable
{
	float onValue = 1;
	float offValue;
	bool toggle;

	/// <summary>
	/// Whether each press flips the button, rather than it being on only while held.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.toggle" )]
	public bool Toggle
	{
		get => toggle;
		set
		{
			toggle = value;
			if ( !toggle ) IsOn = false;
			Refresh();
		}
	}

	/// <summary>
	/// Out while on (±1,000,000).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.on_value" )]
	public float OnValue
	{
		get => onValue;
		set
		{
			onValue = Clean( value, -1000000, 1000000, 1 );
			Refresh();
		}
	}

	/// <summary>
	/// Out while off (±1,000,000).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.off_value" )]
	public float OffValue
	{
		get => offValue;
		set
		{
			offValue = Clean( value, -1000000, 1000000, 0 );
			Refresh();
		}
	}

	/// <summary>
	/// Whether the button is on now. Set by the host.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide]
	public bool IsOn { get; set; }

	/// <summary>
	/// The button's value, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Output( "Out", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id ) => id == "Out" ? Out : null;

	protected override void Evaluate() => Set( "Out", (double)(IsOn ? OnValue : OffValue) );

	/// <summary>
	/// A press starting (<paramref name="down"/>) or ending. Host only.
	/// </summary>
	public void Push( bool down )
	{
		if ( !Networking.IsHost ) return;

		if ( Toggle )
		{
			if ( down ) IsOn = !IsOn;
		}
		else
		{
			IsOn = down;
		}

		Refresh();
	}

	public bool CanPress( IPressable.Event e ) => true;

	public bool Press( IPressable.Event e )
	{
		PushOnHost( true );
		return true;
	}

	public bool Pressing( IPressable.Event e ) => !Toggle;

	public void Release( IPressable.Event e ) => PushOnHost( false );

	/// <summary>
	/// A press or release from a player's machine. The host only takes it from a player whose pawn
	/// is within MaxPressDistance of the button and who is under PressesPerSecond (the Press hook),
	/// so nobody can work someone else's button from across the map or flood it.
	/// </summary>
	[Rpc.Host]
	public void PushOnHost( bool down )
	{
		var press = CircuitHost.Hooks().Press;
		if ( press is not null && !press( this, Rpc.Caller ) ) return;

		Push( down );
	}
}
