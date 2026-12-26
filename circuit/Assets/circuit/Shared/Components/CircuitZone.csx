/// <summary>
/// Sensor: who is standing within its range. Reports the players inside, how many there are, and pulses when
/// somebody comes in or goes. A wired Filter decides who counts. It doesn't look through the map or walls
/// (small things such as chairs and crates don't block it), unless the server allows hidden players. It looks the policy's FinderScansPerSecond times a second, within FinderMaxRange.
/// </summary>
[Title( "#circuit.component.zone" ), Icon( "radar" )]
public sealed class CircuitZone : CircuitComponent
{
	float range = 256;
	double scannedAt = double.NegativeInfinity;
	readonly List<GameObject> inside = new();
	readonly List<GameObject> found = new();

	[Property, ClientEditable, Title( "#circuit.setting.range" ), Range( 1, 4096 )]
	public float Range
	{
		get => range;
		set { if ( MayEditSettings( Rpc.Caller ) ) range = Clean( value, 1, 4096, 256 ); }
	}

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Inside { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Count { get; set; } = new();

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Output( "Inside", CircuitType.Bool, native: true );
		ports.Output( "Count", CircuitType.Number, native: true );
		ports.Output( "Players", CircuitType.Array );
		ports.Output( "Entered", CircuitType.Bool );
		ports.Output( "Left", CircuitType.Bool );
		ports.Output( "Entrant", CircuitType.Entity );
		ports.Output( "Leaver", CircuitType.Entity );
		ports.Input( "On", CircuitType.Bool );
		ports.Setting( "Range", CircuitType.Number );
		ports.Input( "Filter", CircuitType.Entity );
	}

	protected override SignalOutput NativeOutput( string id ) =>
		id == "Inside" ? Inside : id == "Count" ? Count : null;

	/// <summary>How far it reaches: its Range, or the number wired into it, capped by FinderMaxRange.</summary>
	public float Reach
	{
		get
		{
			var most = CircuitHost.Limits().FinderMaxRange;
			var wanted = Clean( SettingNumber( "Range", Range ), 1, 4096, 256 );
			return most > 0 ? Math.Min( wanted, most ) : wanted;
		}
	}

	protected override void Evaluate()
	{
		if ( Networking.IsHost && IsWired( "On" ) && !Bool( "On" ) ) Scan();
	}

	protected override void Think( float delta )
	{
		var now = Time.NowDouble;
		if ( !RateDue( scannedAt, now, CircuitHost.Limits().FinderScansPerSecond ) ) return;
		scannedAt = now;
		Scan();
	}

	/// <summary>Looks who is inside now and sets the outputs. Host only.</summary>
	public void Scan()
	{
		if ( IsWired( "On" ) && !Bool( "On" ) )
		{
			// Switched off it knows nobody; that is not somebody leaving.
			inside.Clear();
			Report( null, null );
			return;
		}

		var reach = Reach;
		found.Clear();
		foreach ( var connection in Connection.All )
		{
			var player = Player.FindForConnection( connection );
			if ( !player.IsValid() || !player.Active ) continue;
			var body = player.GameObject;
			if ( CircuitSensorRead.Middle( body ).Distance( WorldPosition ) > reach || !FilterAllows( "Filter", body ) ) continue;
			// With no query left, whoever was inside stays and nobody new is claimed.
			var sees = Sees( body );
			if ( sees == 1 || sees < 0 && inside.Contains( body ) ) found.Add( body );
		}

		GameObject entrant = null, leaver = null;
		var entered = false;
		var left = false;
		foreach ( var body in found )
			if ( !inside.Contains( body ) ) { entered = true; entrant = body; }
		foreach ( var body in inside )
			if ( !found.Contains( body ) ) { left = true; leaver = body; }
		inside.Clear();
		inside.AddRange( found );
		Report( entered ? entrant : null, left ? leaver : null, entered, left );
	}

	// 1 the zone sees them, 0 it doesn't, -1 this tick's physics budget is spent. Any one body point will do.
	int Sees( GameObject player )
	{
		if ( CircuitHost.Limits()?.AllowHiddenPlayers == true ) return 1;
		foreach ( var point in BodyPoints( player ) )
		{
			if ( !CircuitHost.Hooks().Query( this ) ) return -1;
			if ( Clear( this, player, point ) ) return 1;
		}
		return 0;
	}

	/// <summary>Where a player is looked for: head, chest, hips, knees and feet.</summary>
	public static List<Vector3> BodyPoints( GameObject player )
	{
		var eyes = player.GetComponent<Player>();
		var feet = player.WorldPosition;
		return new List<Vector3>
		{
			eyes.IsValid() ? eyes.EyeTransform.Position : feet + Vector3.Up * 64,
			feet + Vector3.Up * 52, feet + Vector3.Up * 36, feet + Vector3.Up * 20, feet + Vector3.Up * 4
		};
	}

	/// <summary>Whether no map or wall stands between the zone and that point of the player.</summary>
	public static bool Clear( CircuitComponent zone, GameObject player, Vector3 point )
	{
		foreach ( var trace in zone.Scene.Trace.Ray( zone.WorldPosition, point ).IgnoreGameObjectHierarchy( zone.GameObject ).RunAll() )
			if ( trace.Hit && trace.GameObject?.Root != player.Root && Blocks( trace.GameObject ) ) return false;
		return true;
	}

	/// <summary>The map, or something as big as a wall or door: one side at least 72 units and another at least 44.</summary>
	public static bool Blocks( GameObject hit )
	{
		if ( !hit.IsValid() ) return false;
		if ( ToolMode.IsWorldObject( hit ) ) return true;
		var size = hit.GetLocalBounds().Size * hit.WorldScale;
		float x = Math.Abs( size.x ), y = Math.Abs( size.y ), z = Math.Abs( size.z );
		var longest = Math.Max( x, Math.Max( y, z ) );
		var middle = x + y + z - longest - Math.Min( x, Math.Min( y, z ) );
		return longest >= 72 && middle >= 44;
	}

	// Who came and went is in place before the pulse; a pulse lasts until the next look.
	void Report( GameObject entrant, GameObject leaver, bool entered = false, bool left = false )
	{
		if ( entered ) Set( "Entrant", CircuitValue.Of( entrant ) );
		if ( left ) Set( "Leaver", CircuitValue.Of( leaver ) );
		if ( Output( "Players" ).Items.Count != inside.Count || inside.Where( ( x, i ) => Output( "Players" ).Items[i].Entity != x ).Any() )
			Set( "Players", CircuitValue.ArrayOf( inside.Select( x => CircuitValue.Of( x ) ) ) );
		Set( "Count", (double)inside.Count );
		Set( "Inside", inside.Count > 0 );
		Set( "Entered", entered );
		Set( "Left", left );
	}
}
