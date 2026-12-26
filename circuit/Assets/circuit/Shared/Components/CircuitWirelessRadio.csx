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
	bool hadOwner;
	int nativeMask;
	int childCount = -1;
	bool nativeDirty;
	double nextNative;

	public void RetryAfterAdmission()
	{
		sent.Clear();
		Conflicts = "";
	}

	void NativeSample( string slot, float value )
	{
		if ( !Networking.IsHost ) return;
		nativeDirty = true;
		Receive( slot, value );
	}

	// Native zero and disconnect both deliver zero. Check actual stamps after the
	// engine finishes adding or destroying the pair, including initial saved links.
	void ReconcileNative()
	{
		var children = GameObject.Children.Count();
		if ( childCount == children && ((!nativeDirty && nativeMask == 0) || Time.NowDouble < nextNative) ) return;
		childCount = children;
		nativeDirty = false;
		nextNative = Time.NowDouble + 0.2;
		int mask = 0;
		if ( children > 0 )
		{
			foreach ( var link in GameObject.GetComponentsInChildren<ManualLink>( true, true ) )
			{
				if ( !link.IsValid() || link.GameObject.IsDestroyed || link.SignalTarget != this || !link.SignalSource.IsValid() ) continue;
				var index = System.Array.IndexOf( Slots, link.SignalInputId );
				if ( index >= 0 ) mask |= 1 << index;
			}
		}
		if ( mask == nativeMask ) return;
		var lost = nativeMask & (15 ^ mask);
		nativeMask = mask;
		for ( int i = 0; i < Slots.Length; i++ )
		{
			if ( (lost & (1 << i)) == 0 || IsWired( Slots[i] ) ) continue;
			ReleaseSlot( Slots[i] );
			Transmit( Slots[i], null );
			Receive( Slots[i], 0f );
		}
		Refresh();
	}
	[Sync( SyncFlags.FromHost )] public string Conflicts { get; set; } = "";

	public void ReleaseSlot( string slot )
	{
		sent.Remove( slot );
		Conflicts = Conflicts.Replace( slot, "" );
	}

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
			if ( !MayEditSettings( Rpc.Caller ) ) return;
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
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			shared = value;
			Refresh();
		}
	}

	[SignalInput] public float A { get => (float)Number( "A" ); set => NativeSample( "A", value ); }
	[SignalInput] public float B { get => (float)Number( "B" ); set => NativeSample( "B", value ); }
	[SignalInput] public float C { get => (float)Number( "C" ); set => NativeSample( "C", value ); }
	[SignalInput] public float D { get => (float)Number( "D" ); set => NativeSample( "D", value ); }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutA { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutB { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutC { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutD { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		foreach ( var slot in Slots ) ports.Any( slot, true );
		foreach ( var slot in Slots ) ports.Any( "Out" + slot, false, native: true );
		ports.Setting( "Channel", CircuitType.Number );
		ports.Setting( "Shared", CircuitType.Bool );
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

	protected override string ChannelName()
	{
		var owner = Owner;
		if ( owner is not null ) hadOwner = true;
		if ( hadOwner && (owner is null || Connection.Find( owner.Id ) is null) ) return null;
		var number = (int)Math.Clamp( SettingNumber( "Channel", Channel ), 1, 9999 );
		return "radio:" + Scope( owner, SettingBool( "Shared", Shared ) ) + ":" + number;
	}

	protected override void Evaluate()
	{
		Tune();
		foreach ( var slot in Slots )
		{
			// Only what changed since it last sent (nothing counts as 0), so tuning in doesn't
			// talk over a value another radio is sending on a slot this one never used.
			var value = Input( slot );
			var last = sent.TryGetValue( slot, out var previous ) ? previous : CircuitValue.Of( 0.0 );
			if ( last.Same( value ) && (previous is not null || (!IsWired( slot ) &&
				(nativeMask & (1 << System.Array.IndexOf( Slots, slot ))) == 0)) ) continue;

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
		Conflicts = "";
		foreach ( var slot in Slots ) Set( "Out" + slot, 0.0 );
	}

	protected override void Think( float delta )
	{
		ReconcileNative();
		var before = Joined;
		base.Think( delta );
		if ( Joined != before ) Refresh();
	}
}
