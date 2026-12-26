/// <summary>Who a Player Filter lets through. Blocked players are refused by every rule.</summary>
public enum CircuitFilterRule
{
	[Title( "#circuit.choice.rule.lists" )] Lists,
	[Title( "#circuit.choice.rule.me" )] Me,
	[Title( "#circuit.choice.rule.listed" )] ListedPlayers,
	[Title( "#circuit.choice.rule.except" )] EveryoneExceptListed
}

/// <summary>Classify a connected player for Circuit logic. This never grants game permissions.
/// Its Filter output is the rule itself, which other parts and addons ask about any player.</summary>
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
		// SteamID64 text as released, or a player, or a list of either. Empty, both still read as text.
		ports.Input( "AllowList", CircuitType.String ).Any = true;
		ports.Input( "BlockList", CircuitType.String ).Any = true;
		ports.Output( "Allowed", CircuitType.Bool, native: true );
		ports.Output( "Blocked", CircuitType.Bool, native: true );
		ports.Output( "Player", CircuitType.Entity );
		ports.Output( "Players", CircuitType.Array );
		ports.Output( "Filter", CircuitType.Entity );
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
			if ( next == players || !MayChange( Rpc.Caller ) ) return;
			allowedPlayers.Clear();
			blockedPlayers.Clear();
			invalidPlayers = !ParsePlayers( next, allowedPlayers, blockedPlayers );
			players = invalidPlayers ? "!" : next;
			revision++;
			Refresh();
		}
	}

	CircuitFilterRule rule;

	// Saved and edited by name, as before. A part saved with the friends rule, which is gone, admits its
	// owner only: an unknown name must not fall back to a rule that lets others in.
	[Property, ClientEditable, Title( "#circuit.filter.rule" )]
	public string Rule
	{
		get => rule.ToString();
		set
		{
			var found = CircuitFilterRule.Me;
			if ( !MayChange( Rpc.Caller ) ) return;
			foreach ( var known in new[] { CircuitFilterRule.Lists, CircuitFilterRule.ListedPlayers, CircuitFilterRule.EveryoneExceptListed } )
				if ( string.Equals( value, known.ToString(), StringComparison.OrdinalIgnoreCase ) ) found = known;
			Who = found;
		}
	}

	/// <summary>The rule in force.</summary>
	public CircuitFilterRule Who
	{
		get => rule;
		set
		{
			var next = value >= CircuitFilterRule.Lists && value <= CircuitFilterRule.EveryoneExceptListed ? value : CircuitFilterRule.Lists;
			if ( next == rule ) return;
			rule = next;
			revision++;
			Refresh();
		}
	}

	// Sandbox lets whoever has access to an object edit its settings. Who passes is the owner's own choice, so
	// the host also checks the caller. Outside a request the caller is the host itself.
	public bool MayChange( Connection caller ) =>
		!Networking.IsHost || Owner is null || caller is null || caller.IsHost || caller == Owner;

	// Each listed player's last known name, as "id=name" lines. The host writes it from who it sees in the
	// game, so no client's word is taken, and the build keeps it.
	[Property, Sync( SyncFlags.FromHost ), Hide]
	public string KnownNames { get; set; } = "";

	/// <summary>The listed player's name as last seen, or empty.</summary>
	public string NameOf( string id )
	{
		foreach ( var line in (KnownNames ?? "").Split( '\n' ) )
			if ( line.Length > 18 && line[17] == '=' && line.StartsWith( id, StringComparison.Ordinal ) ) return line.Substring( 18 );
		return "";
	}

	void RememberNames()
	{
		var names = new SortedDictionary<long, string>();
		foreach ( var id in allowedPlayers.Concat( blockedPlayers ) )
		{
			var name = NameOf( id.ToString() );
			foreach ( var connection in Connection.All )
				if ( connection.SteamId.ToString() == id.ToString() ) name = connection.DisplayName ?? name;
			name = name.Replace( '\n', ' ' ).Replace( '\r', ' ' );
			if ( name.Length > 0 ) names[id] = name.Length > 32 ? name.Substring( 0, 32 ) : name;
		}
		var next = string.Join( "\n", names.Select( x => x.Key + "=" + x.Value ) );
		if ( next != KnownNames ) KnownNames = next;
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
	int revision;
	int seenRevision;
	double listedAt = double.NegativeInfinity;
	readonly List<GameObject> listed = new();
	readonly List<GameObject> listing = new();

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

	// The same results for an AllowList or BlockList of any kind. An empty port reads as Number 0.
	static int Match( CircuitValue value, long id, int depth = 0 )
	{
		if ( value is null ) return 0;
		switch ( value.Type )
		{
			case CircuitType.String: return Match( value.Text, id );
			case CircuitType.Entity:
				var entity = value.Entity;
				if ( !entity.IsValid() ) return 0;
				var player = entity.GetComponent<Player>();
				var owner = player.IsValid() ? player.Network.Owner : null;
				if ( owner is null ) return 1;
				var text = owner.SteamId.ToString();
				return ReadId( text, 0, text.Length, out var steam ) && steam == id ? 2 : 1;
			case CircuitType.Array:
				if ( depth > 0 ) return -1;
				var result = 0;
				foreach ( var item in value.Items )
				{
					var found = Match( item, id, depth + 1 );
					if ( found < 0 ) return -1;
					result = Math.Max( result, found );
				}
				return result;
			case CircuitType.Number:
			case CircuitType.Bool: return value.Number == 0 ? 0 : -1;
			default: return -1;
		}
	}

	public override bool FilterPasses( GameObject candidate )
	{
		if ( !Networking.IsHost || !candidate.IsValid() ) return false;
		var player = candidate.Components.Get<Player>( FindMode.EverythingInSelfAndAncestors );
		var caller = player.IsValid() ? CurrentPlayer( player.GameObject ) : null;
		return caller is not null && Passes( caller, IsWired( "AllowList" ) );
	}

	bool Passes( Connection caller, bool allowWired )
	{
		var text = caller.SteamId.ToString();
		if ( !ReadId( text, 0, text.Length, out var id ) ) return false;
		if ( invalidPlayers || blockedPlayers.Contains( id ) ) return false;
		var block = Match( Input( "BlockList" ), id );
		if ( block < 0 || block == 2 ) return false;
		var allow = Match( Input( "AllowList" ), id );
		if ( allow < 0 ) return false;
		switch ( Who )
		{
			case CircuitFilterRule.Me: return caller == Owner;
			case CircuitFilterRule.ListedPlayers: return allow == 2 || allowedPlayers.Contains( id );
			case CircuitFilterRule.EveryoneExceptListed: return true;
		}
		if ( (allowWired || allow != 0) && allow != 2 ) return false;
		if ( allowedPlayers.Count != 0 ) return allowedPlayers.Contains( id );
		return allow == 2 || block == 1 || blockedPlayers.Count != 0;
	}

	protected override void Evaluate()
	{
		if ( !Networking.IsHost ) return;
		Set( "Filter", CircuitValue.Of( GameObject ) );
		var entity = Input( "Player" ).Entity;
		UpdateResult( CurrentPlayer( entity ), IsWired( "AllowList" ) );
		ListPlayers();
	}

	// Disconnects and attaching an empty wire need not change a port value.
	protected override void Think( float delta )
	{
		if ( !Networking.IsHost ) return;
		if ( Output( "Filter" ).Entity != GameObject ) Set( "Filter", CircuitValue.Of( GameObject ) );
		var caller = CurrentPlayer( Input( "Player" ).Entity );
		var wired = IsWired( "AllowList" );
		if ( caller != previous || wired != hadAllowWire || revision != seenRevision ) UpdateResult( caller, wired );
		if ( RateDue( listedAt, Time.NowDouble, 4 ) ) ListPlayers();
	}

	// Everyone in the game the rule lets through. Set only when the players change.
	void ListPlayers()
	{
		listedAt = Time.NowDouble;
		RememberNames();
		listing.Clear();
		var wired = IsWired( "AllowList" );
		foreach ( var connection in Connection.All )
		{
			var player = Player.FindForConnection( connection );
			if ( player.IsValid() && player.Active && Passes( connection, wired ) ) listing.Add( player.GameObject );
		}
		if ( listing.SequenceEqual( listed ) ) return;
		listed.Clear();
		listed.AddRange( listing );
		Set( "Players", CircuitValue.ArrayOf( listed.Select( x => CircuitValue.Of( x ) ) ) );
	}

	void UpdateResult( Connection caller, bool wired )
	{
		previous = caller;
		hadAllowWire = wired;
		seenRevision = revision;
		var allowed = caller is not null && Passes( caller, wired );
		// The player is in place before Allowed rises, and gone before Blocked does.
		// Through a variable: a script can't pass a bare null to an overloaded method.
		GameObject passed = null;
		if ( allowed ) passed = Player.FindForConnection( caller )?.GameObject;
		Set( "Player", CircuitValue.Of( passed ) );
		if ( allowed ) Set( "Blocked", false );
		Set( "Allowed", allowed );
		if ( !allowed ) Set( "Blocked", caller is not null );
	}
}
