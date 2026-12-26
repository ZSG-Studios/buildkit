/// <summary>
/// Input: build it into a contraption with a seat. While someone sits there it outputs which
/// movement and action keys they hold, where they look and who they are. Driving and the keys are
/// also Sandbox signal outputs. Everything turns off when they get up.
/// </summary>
[Title( "#circuit.component.pod" ), Icon( "sports_esports" )]
public sealed class CircuitPodController : CircuitComponent, IPlayerControllable, Global.ISaveEvents
{
	/// <summary>
	/// The keys it reports, as output ids.
	/// </summary>
	public static readonly string[] Keys = { "Forward", "Backward", "Left", "Right", "Jump", "Duck", "Run", "Walk", "Attack1", "Attack2", "Reload", "Use" };

	/// <summary>
	/// The Sandbox input action each of <see cref="Keys"/> reads, in the same order.
	/// </summary>
	public static readonly string[] Actions = { "Forward", "Backward", "Left", "Right", "Jump", "Duck", "Run", "Walk", "attack1", "attack2", "Reload", "Use" };

	/// <summary>
	/// Whether someone is driving, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Driving { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool] public SignalOutput Forward { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool] public SignalOutput Backward { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool] public SignalOutput Left { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool] public SignalOutput Right { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool] public SignalOutput Jump { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool] public SignalOutput Duck { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool] public SignalOutput Run { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool] public SignalOutput Walk { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool] public SignalOutput Attack1 { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool] public SignalOutput Attack2 { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool] public SignalOutput Reload { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool] public SignalOutput Use { get; set; } = new();

	protected override void OnEnabled()
	{
		base.OnEnabled();
		// An unused seat receives no control tick until someone sits down.
		if ( Networking.IsHost && string.IsNullOrEmpty( FieldText ) )
			FieldText = Output( "Driving" ).IsOn ? "DRIVING" : "VACANT";
	}

	public SignalOutput NativeSeatOutput( string id ) => NativeOutput( id );

	public void BeforeSave( string filename )
	{
		if ( Networking.IsHost ) NativeRestore().Handle( this, true );
	}

	public static CircuitPodSaveHook NativeRestore() => nativeRestore;
	static readonly CircuitPodSaveHook nativeRestore = new();

	// Sync restoration can overwrite the label after OnEnabled, before any control tick.
	public void AfterLoad( string filename )
	{
		if ( !Networking.IsHost ) return;
		var reading = Output( "Driving" ).IsOn ? "DRIVING" : "VACANT";
		if ( FieldText != reading ) FieldText = reading;
		NativeRestore().Handle( this, false );
	}

	bool ejectHeld;

	protected override void Evaluate()
	{
		var eject = Bool( "Eject" );
		var rose = eject && !ejectHeld;
		ejectHeld = eject;
		if ( (rose || Bool( "Lock" )) && Output( "Driver" )?.Entity is { } driver && driver.IsValid() ) Unseat( driver );
	}

	/// <summary>Host: stand the driver up, only from a seat that belongs to this part's owner.</summary>
	void Unseat( GameObject driver )
	{
		var controller = driver.GetComponent<PlayerController>();
		var chair = driver.GetComponentInParent<BaseChair>();
		if ( !controller.IsValid() || !chair.IsValid() || Owner is null ||
			chair.GetComponentInParent<Ownable>( true )?.Owner != Owner ) return;
		chair.Eject( controller );
	}

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Eject", CircuitType.Bool );
		ports.Input( "Lock", CircuitType.Bool );
		ports.Output( "Driving", CircuitType.Bool, native: true );
		foreach ( var key in Keys ) ports.Output( key, CircuitType.Bool, native: true );
		ports.Output( "Aim", CircuitType.Angle );
		ports.Output( "Driver", CircuitType.Entity );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		switch ( id )
		{
			case "Driving": return Driving;
			case "Forward": return Forward;
			case "Backward": return Backward;
			case "Left": return Left;
			case "Right": return Right;
			case "Jump": return Jump;
			case "Duck": return Duck;
			case "Run": return Run;
			case "Walk": return Walk;
			case "Attack1": return Attack1;
			case "Attack2": return Attack2;
			case "Reload": return Reload;
			case "Use": return Use;
			default: return null;
		}
	}

	/// <summary>
	/// The host's control tick: reads the seated player (nobody once they get up).
	/// </summary>
	public void OnControl()
	{
		var player = ControlContext.Player;
		var connection = player.IsValid() ? player.Network.Owner : null;
		if ( connection is null )
		{
			Drive( null, null, Angles.Zero );
			return;
		}

		if ( Bool( "Lock" ) )
		{
			Unseat( player.GameObject );
			// A seat that is not the owner's cannot be locked, so it still drives.
			if ( !player.IsDriving ) { Drive( null, null, Angles.Zero ); return; }
		}
		Drive( player.GameObject, ( string action ) => connection.Down( action ), player.EyeTransform.Rotation.Angles() );
	}

	/// <summary>
	/// Sets the outputs for <paramref name="driver"/> (null: nobody), whose keys
	/// <paramref name="down"/> reports, looking along <paramref name="aim"/>. Host only.
	/// </summary>
	public void Drive( GameObject driver, System.Func<string, bool> down, Angles aim )
	{
		if ( !Networking.IsHost ) return;

		var active = driver.IsValid() && down is not null;
		// A seat swap can happen without an intervening vacant control tick.
		if ( active && Output( "Driver" ).Entity != driver && Output( "Driving" ).IsOn )
			Publish( false, null, null, Angles.Zero );
		Publish( active, driver, down, aim );
	}

	void Publish( bool active, GameObject driver, System.Func<string, bool> down, Angles aim )
	{
		Set( "Driving", active );
		FieldText = active ? "DRIVING" : "VACANT";
		for ( var i = 0; i < Keys.Length; i++ ) Set( Keys[i], active && down( Actions[i] ) );
		Set( "Aim", active ? aim : Angles.Zero );
		Set( "Driver", CircuitValue.Of( (GameObject)(active ? driver : null) ) );
	}
}

public class CircuitPodSaveApi
{
	public virtual void Handle( CircuitPodController pod, bool saving ) { }
}

public sealed class CircuitPodSaveHook
{
	public CircuitPodSaveApi Host { get; set; }
	public void Handle( CircuitPodController pod, bool saving ) => Host?.Handle( pod, saving );
}
