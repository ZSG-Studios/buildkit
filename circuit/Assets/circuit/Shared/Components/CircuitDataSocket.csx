/// <summary>
/// Comms: the fixed end of a data connection. Without a plug it looks SocketScansPerSecond times a
/// second (the policy's) and takes the nearest free
/// data plug within its Range whose owner its own owner has access to (a plug nobody owns is free
/// to take), welding the plug's prop to its own if Weld is set and its owner has
/// access to that prop. Once plugged, its A–D inputs come out of the plug's OutA–OutD and the
/// plug's come out of its own. It lets go when Eject turns on, or when the plug is pulled beyond
/// twice its Range. Eject and Connected are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.component.socket" ), Icon( "electrical_services" )]
public sealed class CircuitDataSocket : CircuitComponent
{
	float range = 16;
	bool weld = true;
	double scannedAt = double.NegativeInfinity;

	/// <summary>
	/// How close a plug must come to plug in, in units (1–128).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.range" ), Range( 1, 128 )]
	public float Range
	{
		get => range;
		set { if ( MayEditSettings( Rpc.Caller ) ) range = Clean( value, 1, 128, 16 ); }
	}

	/// <summary>
	/// Whether a plug that plugs in is welded in place.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.weld" )]
	public bool Weld
	{
		get => weld;
		set { if ( MayEditSettings( Rpc.Caller ) ) weld = value; }
	}

	/// <summary>
	/// Lets the plug go when it turns on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Eject { get => Bool( "Eject" ); set => Receive( "Eject", value ); }

	/// <summary>
	/// Whether a plug is in, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Connected { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutA { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutB { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutC { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutD { get; set; } = new();

	/// <summary>
	/// The plug in it, or null. Host only.
	/// </summary>
	public CircuitDataPlug Plug { get; set; }

	/// <summary>
	/// The weld holding the plug, or null. Host only.
	/// </summary>
	public GameObject Hold { get; set; }

	// How close counts now: the wired Range, else the setting, within the setting's limits.
	float Reach => Math.Clamp( SettingNumber( "Range", Range ), 1, 128 );

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		CircuitDataPlug.DefineSlots( ports );
		ports.Input( "Eject", CircuitType.Bool );
		ports.Setting( "Range", CircuitType.Number );
		ports.Setting( "Weld", CircuitType.Bool );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		switch ( id )
		{
			case "OutA": return OutA;
			case "OutB": return OutB;
			case "OutC": return OutC;
			case "OutD": return OutD;
			case "Connected": return Connected;
			default: return null;
		}
	}

	protected override void Evaluate()
	{
		var eject = Bool( "Eject" );
		if ( eject && (Plug is not null || Hold.IsValid()) ) Release();
		Exchange();
	}

	protected override void Think( float delta )
	{
		if ( Plug is not null && (!Plug.IsValid() || !Plug.Active || Plug.Socket != this || Bool( "Eject" ) ||
			Plug.Scene != Scene || Plug.WorldPosition.Distance( WorldPosition ) > Reach * 2 ||
			!CircuitPhysics.MayTouch( this, Plug.GameObject )) ) Release();
		if ( !Plug.IsValid() && !Bool( "Eject" ) )
		{
			var now = Time.NowDouble;
			if ( RateDue( scannedAt, now, CircuitHost.Limits().SocketScansPerSecond ) )
			{
				scannedAt = now;
				Connect( Nearest() );
			}
		}

		Exchange();
	}

	/// <summary>
	/// The nearest free plug within Range that its owner has access to, or null. Walks the
	/// enabled plugs only (<see cref="CircuitDataPlug.All"/>), checking distance before access.
	/// </summary>
	public CircuitDataPlug Nearest()
	{
		CircuitDataPlug best = null;
		var bestDistance = Reach;
		var here = WorldPosition;
		var root = GameObject.Root;

		foreach ( var plug in CircuitDataPlug.All() )
		{
			if ( !plug.IsValid() || !plug.Active || plug.Socket.IsValid() || plug.Scene != Scene ) continue;

			var distance = plug.WorldPosition.Distance( here );
			if ( distance > bestDistance || plug.GameObject.Root == root ) continue;
			if ( !CircuitPhysics.MayTouch( this, plug.GameObject ) ) continue;

			bestDistance = distance;
			best = plug;
		}

		return best;
	}

	/// <summary>
	/// Plugs <paramref name="plug"/> in, if it's free and nothing is plugged in yet. Host only.
	/// </summary>
	public bool Connect( CircuitDataPlug plug )
	{
		if ( !Networking.IsHost || !Active || Bool( "Eject" ) || Plug.IsValid() || !plug.IsValid() || !plug.Active ||
			plug.Socket.IsValid() || plug.Scene != Scene || plug.GameObject.Root == GameObject.Root ||
			plug.WorldPosition.Distance( WorldPosition ) > Reach || !CircuitPhysics.MayTouch( this, plug.GameObject ) ) return false;

		Plug = plug;
		plug.Socket = this;

		var body = CircuitPhysics.Body( plug );
		if ( SettingBool( "Weld", Weld ) && body.IsValid() && CircuitPhysics.MayJoin( this, body.GameObject ) ) Hold = CircuitPhysics.Join( CircuitPhysics.Body( this )?.GameObject ?? GameObject, body.GameObject, true );

		Exchange();
		return true;
	}

	/// <summary>
	/// Lets the plug go. Host only.
	/// </summary>
	public void Release()
	{
		Hold = CircuitPhysics.Drop( Hold );
		var plug = Plug;
		Plug = null;

		if ( plug.IsValid() && plug.Socket == this )
		{
			plug.Socket = null;
			plug.Carry( null );
		}

		Exchange();
	}

	/// <summary>
	/// Copies both ends' inputs to the other's outputs.
	/// </summary>
	void Exchange()
	{
		if ( !Networking.IsHost ) return;

		var plug = Plug.IsValid() ? Plug : null;
		foreach ( var slot in CircuitDataPlug.Slots ) Set( "Out" + slot, plug?.Input( slot ) ?? CircuitValue.Of( 0.0 ) );
		Set( "Connected", plug is not null );
		FieldText = plug is not null ? "LINK" : "";
		plug?.Carry( this );
	}

	protected override void OnDisabled()
	{
		Release();
		base.OnDisabled();
	}
}
