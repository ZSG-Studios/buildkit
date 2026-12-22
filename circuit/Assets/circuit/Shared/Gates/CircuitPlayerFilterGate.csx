/// <summary>Classify a connected player for Circuit logic. This never grants game permissions.</summary>
[Title( "#circuit.gate.player_filter" ), Icon( "person_search" )]
public sealed class CircuitPlayerFilterGate : CircuitComponent
{
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Allowed { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Blocked { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Player", CircuitType.Entity );
		ports.Input( "AllowList", CircuitType.String );
		ports.Input( "BlockList", CircuitType.String );
		ports.Output( "Allowed", CircuitType.Bool, native: true );
		ports.Output( "Blocked", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id ) =>
		id == "Allowed" ? Allowed : id == "Blocked" ? Blocked : null;

	// One host-applied setting keeps a move between lists atomic. Only Steam IDs are saved.
	public const int MaxPlayers = 128;
	string players = "";
	readonly HashSet<long> allowedPlayers = new();
	readonly HashSet<long> blockedPlayers = new();
	bool invalidPlayers;

	[Property, ClientEditable, Title( "#circuit.filter.players" )]
	public string Players
	{
		get => players;
		set
		{
			var next = value ?? "";
			if ( next == players ) return;
			allowedPlayers.Clear();
			blockedPlayers.Clear();
			invalidPlayers = !ParsePlayers( next, allowedPlayers, blockedPlayers );
			players = invalidPlayers ? "!" : next;
			Refresh();
		}
	}

	public static bool ParsePlayers( string value, HashSet<long> allow, HashSet<long> block )
	{
		if ( string.IsNullOrEmpty( value ) ) return true;
		if ( value.Length > MaxPlayers * 19 - 1 ) return false;
		foreach ( var token in value.Split( ',' ) )
		{
			if ( token.Length != 18 || (token[0] != '+' && token[0] != '-') ||
				!ReadId( token, 1, 17, out var id ) || allow.Contains( id ) || block.Contains( id ) ) return false;
			if ( token[0] == '+' ) allow.Add( id );
			else block.Add( id );
		}
		return true;
	}

	public static bool PlayerId( string text )
		=> text is not null && ReadId( text, 0, text.Length, out var id );


	public override bool Thinks => true;
	Connection previous;
	bool hadAllowWire;

	Connection CurrentPlayer( GameObject entity )
	{
		if ( !entity.IsValid() || entity.IsDestroyed || entity.Scene != Scene || Scene != Game.ActiveScene ) return null;
		var player = entity.GetComponent<Player>();
		if ( !player.IsValid() || !player.Active || player.GameObject != entity ) return null;
		var caller = player.Network.Owner;
		return caller is not null && caller.Id != Guid.Empty && Connection.Find( caller.Id ) == caller &&
			Player.FindForConnection( caller ) == player ? caller : null;
	}

	// A public individual SteamID64 contains a nonzero 32-bit account number.
	// Never round it through a Circuit Number, which cannot distinguish adjacent IDs.
	static bool ReadId( string text, int start, int length, out long id )
	{
		id = 0;
		if ( length != 17 ) return false;
		for ( var i = start; i < start + length; i++ )
		{
			var c = text[i];
			if ( c < '0' || c > '9' ) return false;
			id = id * 10 + (c - '0');
		}
		return id > 76561197960265728L && id <= 76561202255233023L;
	}

	// -1 invalid, 0 empty, 1 populated without a match, 2 matched.
	// Continue after a match so malformed trailing entries cannot be ignored.
	static int Match( string text, long id )
	{
		var result = 0;
		var start = 0;
		for ( var i = 0; i <= text.Length; i++ )
		{
			if ( i < text.Length && text[i] != ',' && !char.IsWhiteSpace( text[i] ) ) continue;
			if ( i > start )
			{
				if ( !ReadId( text, start, i - start, out var entry ) ) return -1;
				if ( entry == id ) result = 2;
				else if ( result == 0 ) result = 1;
			}
			start = i + 1;
		}
		return result;
	}

	bool Passes( Connection caller, bool allowWired )
	{
		var text = caller.SteamId.ToString();
		if ( !ReadId( text, 0, text.Length, out var id ) ) return false;
		if ( invalidPlayers || blockedPlayers.Contains( id ) ) return false;
		var block = Match( Text( "BlockList" ), id );
		if ( block < 0 || block == 2 ) return false;
		var allow = Match( Text( "AllowList" ), id );
		if ( allow < 0 || (allowWired || allow != 0) && allow != 2 ) return false;
		if ( allowedPlayers.Count != 0 ) return allowedPlayers.Contains( id );
		return allow == 2 || block == 1 || blockedPlayers.Count != 0;
	}

	protected override void Evaluate()
	{
		if ( !Networking.IsHost ) return;
		var entity = Input( "Player" ).Entity;
		CircuitHost.Hooks().Thinking?.Invoke( this, entity.IsValid() && !entity.IsDestroyed );
		UpdateResult( CurrentPlayer( entity ), IsWired( "AllowList" ) );
	}

	// Disconnects and attaching an empty string wire need not change a port value.
	protected override void Think( float delta )
	{
		if ( !Networking.IsHost ) return;
		var entity = Input( "Player" ).Entity;
		var caller = CurrentPlayer( entity );
		var wired = IsWired( "AllowList" );
		if ( !entity.IsValid() || entity.IsDestroyed ) CircuitHost.Hooks().Thinking?.Invoke( this, false );
		if ( caller != previous || wired != hadAllowWire ) UpdateResult( caller, wired );
	}

	void UpdateResult( Connection caller, bool wired )
	{
		previous = caller;
		hadAllowWire = wired;
		var allowed = caller is not null && Passes( caller, wired );
		// Clear the previous result before raising its opposite.
		if ( allowed ) Set( "Blocked", false );
		Set( "Allowed", allowed );
		if ( !allowed ) Set( "Blocked", caller is not null );
	}
}
