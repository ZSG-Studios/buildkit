/// <summary>
/// Input: a fixed number on Out and a fixed text on Text, both set in its settings. Out is also a
/// Sandbox signal output. A Secret constant keeps both to the host and shows them as stars.
/// </summary>
[Title( "#circuit.component.constant" ), Icon( "pin" )]
public sealed class CircuitConstant : CircuitComponent
{
	float number;
	string message = "";
	bool secret;

	/// <summary>
	/// Keeps the number and text on the host: shown as stars and never sent to players. Turning it off shows
	/// them again, unchanged. Its Sandbox signal output stays silent meanwhile. Sending the value on to a
	/// screen, radio or chip shows it there.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.secret" )]
	[Description( "#circuit.setting.secret.hint" )]
	public bool Secret
	{
		get => secret;
		set
		{
			if ( MayChange( Rpc.Caller ) ) Keep( value );
		}
	}

	// Sandbox lets whoever has access to an object edit its settings, and this one can set a PIN, so the host
	// also checks the caller. Outside a request the caller is the host itself.
	public bool MayChange( Connection caller ) => OwnerOrHost( caller );

	// Secret itself, without asking who: a wire or its undo decides this on the host.
	void Keep( bool value )
	{
		if ( value == secret ) return;
		secret = value;
		// Evaluate sends nothing for an unchanged number, so the stock wire is told here.
		if ( Networking.IsHost && Active ) Out.Emit( this, value ? 0f : number );
		Refresh();
	}

	// A secret is saved and copied as a ticket. The host keeps the value itself (CircuitSecretStore), so
	// the ticket tells a player nothing.
	string ticket = "";
	bool redeem;

	/// <summary>What a save or copy of a secret Constant carries instead of its value. Sending the part to
	/// players reads it too, so the store gives one value one ticket and holds a limited number.</summary>
	[Property, Hide]
	public string Sealed
	{
		get
		{
			if ( !secret ) return "";
			// Not yet redeemed, it passes on as it came.
			if ( !Networking.IsHost || redeem ) return ticket;
			var owner = Owner is { } connection ? connection.SteamId.ToString() : CircuitSecretStore.OwnerOf( ticket );
			return ticket = CircuitSecretStore.Keep( owner, number, message );
		}
		set
		{
			ticket = value ?? "";
			redeem = ticket.Length > 0;
		}
	}

	public override bool Thinks => true;

	// Not at once: the first evaluation can run while the load is still setting properties. By the next
	// tick they are all in place, and a paste has its owner.
	protected override void Think( float delta )
	{
		if ( !redeem ) return;
		Redeem();
		Refresh();
	}

	// A load or paste gets its value back only for who sealed it or the host. No owner means a saved game
	// whose owner is away: a paste always has one.
	void Redeem()
	{
		if ( !redeem || !Networking.IsHost ) return;
		redeem = false;
		var owner = Owner;
		if ( secret && CircuitSecretStore.Find( ticket ) is { } kept &&
			(owner is null || owner.IsHost || owner.SteamId.ToString() == kept.Owner) )
		{
			number = float.IsFinite( kept.Number ) ? kept.Number : 0;
			message = CircuitValue.Of( kept.Message ?? "" ).Text;
		}
	}

	// What could already be read when a wire made this secret, so undoing that wire shows no more.
	float openNumber;
	string openMessage = "";

	/// <summary>The PIN wires players made from this Constant. Host only.</summary>
	public List<CircuitPinFeed> PinFeeds { get; set; } = new();

	/// <summary>Turns Secret on. False when it already is.</summary>
	public bool MakeSecret()
	{
		if ( secret ) return false;
		openNumber = number;
		openMessage = message;
		Keep( true );
		return true;
	}

	/// <summary>Turns Secret off again if the value is still the one that could be read before.</summary>
	public void Reopen()
	{
		if ( number == openNumber && message == openMessage ) Keep( false );
	}

	/// <summary>
	/// The number on Out.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.value" )]
	public float Value
	{
		// Sandbox sends a part's properties to every player, so a secret is never read back through one.
		get => secret ? 0 : number;
		set
		{
			if ( !MayChange( Rpc.Caller ) ) return;
			number = float.IsFinite( value ) ? value : 0;
			Refresh();
		}
	}

	/// <summary>
	/// The text on Text (cut to <see cref="CircuitValue.MaxTextLength"/>).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.text" )]
	public string Message
	{
		get => secret ? "" : message;
		set
		{
			if ( !MayChange( Rpc.Caller ) ) return;
			message = CircuitValue.Of( value ?? "" ).Text;
			Refresh();
		}
	}

	/// <summary>
	/// The number, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Output( "Out", CircuitType.Number, native: true );
		ports.Output( "Text", CircuitType.String );
	}

	protected override SignalOutput NativeOutput( string id ) => id == "Out" && !secret ? Out : null;


	protected override void Evaluate()
	{
		Set( "Out", (double)number );
		Set( "Text", message );
	}
}

/// <summary>One PIN wire and the part it feeds. (The script host loads no tuples.)</summary>
public sealed class CircuitPinFeed
{
	public CircuitComponent Target { get; set; }
	public CircuitWire Wire { get; set; }
}

/// <summary>
/// The values of secret Constants, in a file only the host has, one per ticket. Bounded: the longest
/// unused go first. A ticket it no longer knows, or a damaged file, only means a blank value.
/// </summary>
public static class CircuitSecretStore
{
	public const int PerOwner = 128;
	public const int InAll = 2048;

	static readonly string[] file = { "circuit/secrets.json" };
	static readonly bool[] loaded = { false };
	static readonly Dictionary<string, CircuitKeptSecret> entries = new();

	public static string File() => file[0];

	/// <summary>Tests use their own file. Also reads it afresh.</summary>
	public static void Use( string path )
	{
		file[0] = path;
		loaded[0] = false;
	}

	public static int Count()
	{
		Load();
		return entries.Count;
	}

	public static CircuitKeptSecret Find( string ticket )
	{
		Load();
		if ( ticket is null || !entries.TryGetValue( ticket, out var kept ) ) return null;
		kept.Used = Next();
		return kept;
	}

	public static string OwnerOf( string ticket ) => Find( ticket )?.Owner ?? "";

	/// <summary>The ticket for this value: the same one as before for the same owner. None for a blank value.</summary>
	public static string Keep( string owner, float number, string message )
	{
		message = CircuitValue.Of( message ?? "" ).Text;
		if ( number == 0 && message.Length == 0 ) return "";
		Load();
		foreach ( var pair in entries )
		{
			if ( pair.Value.Owner != owner || pair.Value.Number != number || pair.Value.Message != message ) continue;
			pair.Value.Used = Next();
			return pair.Key;
		}

		var ticket = Guid.NewGuid().ToString( "N" );
		entries[ticket] = new CircuitKeptSecret { Owner = owner, Number = number, Message = message, Used = Next() };
		Drop( entries.Where( x => x.Value.Owner == owner ), PerOwner );
		Drop( entries, InAll );
		try
		{
			FileSystem.Data.CreateDirectory( "circuit" );
			FileSystem.Data.WriteAllText( File(), Json.Serialize( entries ) );
		}
		catch ( Exception error )
		{
			Log.Warning( $"Circuit could not write its secrets: {error.Message}" );
		}
		return ticket;
	}

	static long Next() => entries.Count == 0 ? 1 : entries.Values.Max( x => x.Used ) + 1;

	static void Drop( IEnumerable<KeyValuePair<string, CircuitKeptSecret>> from, int keep )
	{
		foreach ( var ticket in from.OrderByDescending( x => x.Value.Used ).Skip( keep ).Select( x => x.Key ).ToList() )
			entries.Remove( ticket );
	}

	static void Load()
	{
		if ( loaded[0] ) return;
		loaded[0] = true;
		entries.Clear();
		try
		{
			if ( !FileSystem.Data.FileExists( File() ) ) return;
			foreach ( var pair in Json.Deserialize<Dictionary<string, CircuitKeptSecret>>( FileSystem.Data.ReadAllText( File() ) ) )
				if ( pair.Value is not null ) entries[pair.Key] = pair.Value;
		}
		catch ( Exception error )
		{
			Log.Warning( $"Circuit could not read its secrets, starting empty: {error.Message}" );
		}
	}
}

public sealed class CircuitKeptSecret
{
	public string Owner { get; set; }
	public float Number { get; set; }
	public string Message { get; set; }
	public long Used { get; set; }
}

/// <summary>Which port values are only ever shown as stars. Every readout asks here.</summary>
public static class CircuitSecrets
{
	// Always this many, so they say nothing about how long a value is.
	public const string Stars = "****";

	public static bool Hidden( CircuitComponent part, CircuitPort port )
	{
		if ( port is null ) return false;
		if ( !port.IsInput ) return part is CircuitConstant constant && constant.Secret;
		if ( IsPin( part, port.Id ) ) return true;

		// Anything a secret Constant is wired straight into. Wires are the host's, which makes every readout.
		foreach ( var wire in part.Wires )
			if ( wire?.Source is CircuitConstant { Secret: true } && string.Equals( wire.Input, port.Id, StringComparison.OrdinalIgnoreCase ) ) return true;
		return false;
	}

	/// <summary>Whether <paramref name="input"/> of <paramref name="part"/> is a keypad's PIN.</summary>
	public static bool IsPin( CircuitComponent part, string input ) =>
		(part is CircuitKeypad || part is CircuitDoorDevice) && string.Equals( input, "PIN", StringComparison.OrdinalIgnoreCase );

	/// <summary>The value as a player may read it.</summary>
	public static string Shown( CircuitComponent part, CircuitPort port ) =>
		Hidden( part, port ) ? Stars : port?.Value?.ToString();
}
