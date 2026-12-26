/// <summary>
/// Input: on while its owner (or the player in a seat it's built into) holds its key, or while
/// one of its owner's numpad outputs on the same numpad key is on. Out is the value while on,
/// 0 while off; in toggle mode each press flips it. Out is also a Sandbox signal output.
/// </summary>
[Title( "#circuit.component.numpad" ), Icon( "dialpad" )]
public sealed class CircuitNumpadInput : CircuitChannelComponent, IPlayerControllable
{
	float onValue = 1;
	int pad;
	bool keyDown;
	bool padDown;
	bool held;
	bool toggle;
	bool initialized;
	bool waitForRelease;

	ClientInput ownKey;
	/// <summary>
	/// The key or input action that presses it, read from its owner, or from whoever sits in a
	/// seat it's built into.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.key" )]
	public ClientInput Key { get => ownKey; set { if ( MayEditSettings( Rpc.Caller ) ) ownKey = value; } }

	/// <summary>
	/// The numpad key (0–9) its owner's numpad outputs press it on.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.pad" ), Range( 0, 9 )]
	public int Pad
	{
		get => pad;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			pad = Math.Clamp( value, 0, 9 );
			if ( Joined is not null ) Tune();
		}
	}

	/// <summary>
	/// Whether each press flips it, rather than it being on only while held.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.toggle" )]
	public bool Toggle
	{
		get => toggle;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			if ( value == toggle ) return;
			toggle = value;
			// IsOn can deserialize before Toggle. Only a subsequent host edit resets a latch.
			if ( !Networking.IsHost || !initialized ) return;
			waitForRelease = held;
			IsOn = false;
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
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			onValue = Clean( value, -1000000, 1000000, 1 );
			Refresh();
		}
	}

	/// <summary>
	/// Whether it's on now. Set by the host.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide]
	public bool IsOn { get; set; }

	/// <summary>
	/// The value, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Lock", CircuitType.Bool );
		ports.Input( "Reset", CircuitType.Bool );
		ports.Output( "Out", CircuitType.Number, native: true );
		ports.Output( "Active", CircuitType.Bool );
	}

	protected override SignalOutput NativeOutput( string id ) => id == "Out" ? Out : null;

	protected override string ChannelName() => CircuitNumpadOutput.ChannelFor( Owner, Pad );

	protected override void Evaluate()
	{
		// Lock holds it off, Reset clears a latch. A key still down must be released first.
		if ( IsOn && (Bool( "Lock" ) || Bool( "Reset" )) )
		{
			waitForRelease = held;
			IsOn = false;
		}
		Set( "Out", IsOn ? (double)OnValue : 0.0 );
		Set( "Active", IsOn );
	}

	protected override void OnEnabled()
	{
		// Clear a saved Hold before Attach emits Out and Tune joins the live channel.
		if ( Networking.IsHost )
		{
			initialized = true;
			if ( !Toggle )
			{
				// Retuned clears padDown before the bus replays a live sender.
				// A cached key sample from before disable is not a live Hold.
				keyDown = false;
				IsOn = false;
			}
		}
		base.OnEnabled();
	}

	/// <summary>
	/// The host's control tick: whether the key is held now.
	/// </summary>
	protected override void Retuned()
	{
		padDown = false;
		Apply();
	}

	public void OnControl() => PressKey( Key.Down() );

	/// <summary>
	/// The key went down or up. Host only.
	/// </summary>
	public void PressKey( bool down )
	{
		keyDown = down;
		Apply();
	}

	/// <summary>
	/// A numpad output on its key turned on or off.
	/// </summary>
	public override void Hear( string channel, string slot, CircuitValue value )
	{
		if ( channel != Joined || slot != CircuitNumpadOutput.Slot ) return;

		padDown = value.IsOn;
		Apply();
	}

	void Apply()
	{
		if ( !Networking.IsHost ) return;

		var down = (keyDown || padDown) && !Bool( "Lock" );
		if ( !down ) waitForRelease = false;
		if ( waitForRelease ) return;
		var pressed = down && !held;
		held = down;

		var on = Toggle ? (pressed ? !IsOn : IsOn) : down;
		if ( on == IsOn ) return;

		IsOn = on;
		Refresh();
	}
}
