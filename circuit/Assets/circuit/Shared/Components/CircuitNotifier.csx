/// <summary>
/// Comms: shows a short on-screen notice each time Send turns on. The text is the wired Message, or
/// the Message setting. Its owner always gets the notice. With <see cref="Others"/> on, a player who
/// presses Use on it gets it too, until they press Use again or leave. The host decides who receives
/// and how often (<see cref="CircuitNotifierBudget"/>).
/// </summary>
[Title( "#circuit.component.notifier" ), Icon( "notifications" )]
public sealed class CircuitNotifier : CircuitComponent, Component.IPressable
{
	static readonly CircuitNotifierBudget budget = new();
	readonly HashSet<Guid> subscribers = new();
	Guid subscribedTo;
	string message = "Signal received";
	bool wasSend;

	/// <summary>The notice text while the Message input is unwired: one line, up to 48 characters.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.notifier_message" )]
	public string Message
	{
		get => message;
		set { if ( MayEditSettings( Rpc.Caller ) ) message = CleanLabel( value ); }
	}

	bool ownOthers;
	/// <summary>Whether other players may ask for this device's notices. Off: only the owner gets them.</summary>
	[Property, ClientEditable, Sync( SyncFlags.FromHost ), Title( "#circuit.setting.notifier_others" )]
	public bool Others { get => ownOthers; set { if ( MayEditSettings( Rpc.Caller ) ) ownOthers = value; } }

	/// <summary>Sends when it turns on, as a stock Sandbox signal input.</summary>
	[SignalInput]
	public bool Send { get => Bool( "Send" ); set => Receive( "Send", value ); }

	/// <summary>How many notices the host has sent (host only).</summary>
	public int Sent { get; set; }

	/// <summary>How many the rate limits have dropped (host only).</summary>
	public int Dropped { get; set; }

	/// <summary>The text of the last notice shown on this machine.</summary>
	public string LastShown { get; set; } = "";

	/// <summary>Clears every device's and player's send allowance.</summary>
	public static void ResetRates() => budget.Reset();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Send", CircuitType.Bool );
		ports.Input( "Message", CircuitType.String );
	}

	protected override void Evaluate()
	{
		var send = Bool( "Send" );
		if ( send && !wasSend ) Notify( Time.NowDouble );
		wasSend = send;
	}

	/// <summary>
	/// Sends the notice to everyone who gets it if the rate allows at <paramref name="now"/>.
	/// Returns whether it was sent. Host only.
	/// </summary>
	public bool Notify( double now )
	{
		if ( !Networking.IsHost || !Active ) return false;
		var owner = Owner;
		if ( owner is null ) return false;

		var text = IsWired( "Message" ) ? CleanLabel( Text( "Message" ) ) : Message;
		if ( text.Length == 0 ) return false;

		if ( !budget.Send( GameObject.Id, owner.Id, now ) )
		{
			Dropped++;
			return false;
		}

		Forget( owner );
		foreach ( var player in Connection.All )
		{
			if ( !CircuitNotifierBudget.Gets( player.Id, owner.Id, Others, subscribers ) ) continue;
			var own = player.Id == owner.Id;
			if ( !own && !budget.Receive( player.Id, now ) ) continue;
			Tell( player, own ? "" : owner.DisplayName, text, "" );
		}

		Sent++;
		return true;
	}

	// Consent was given to one owner, and ends with the session that gave it.
	void Forget( Connection owner )
	{
		if ( subscribedTo != owner.Id ) subscribers.Clear();
		subscribedTo = owner.Id;
		// A loop, not RemoveWhere: the script host refuses a component's lambda called from another file.
		foreach ( var id in subscribers.ToArray() )
			if ( Connection.Find( id ) is null ) subscribers.Remove( id );
	}

	public bool CanPress( IPressable.Event e ) => Active && Others && Owner != Connection.Local;

	public bool Press( IPressable.Event e )
	{
		if ( !CanPress( e ) ) return false;
		SubscribeOnHost();
		return true;
	}

	public IPressable.Tooltip? GetTooltip( IPressable.Event e ) =>
		CanPress( e ) ? new IPressable.Tooltip( "#circuit.notifier.use", "notifications", "" ) : null;

	/// <summary>Turns this device's notices on or off for the caller.</summary>
	[Rpc.Host]
	public void SubscribeOnHost() => Subscribe( Rpc.Caller );

	/// <summary>Host check behind Use: a shared device, another player, within reach and rate.</summary>
	public bool Subscribe( Connection caller )
	{
		if ( !Networking.IsHost || caller is null || !Active || !Others ) return false;
		var owner = Owner;
		if ( owner is null || owner.Id == caller.Id ) return false;
		var press = CircuitHost.Hooks().Press;
		if ( CircuitHost.Hooks().Host is null || !press( this, caller ) ) return false;

		Forget( owner );
		var on = !subscribers.Remove( caller.Id );
		if ( on ) subscribers.Add( caller.Id );
		Tell( caller, "", "", on ? "circuit.notifier.on" : "circuit.notifier.off" );
		return true;
	}

	void Tell( Connection player, string from, string text, string phrase )
	{
		if ( player == Connection.Local )
		{
			Show( from, text, phrase );
			return;
		}

		using ( Rpc.FilterInclude( player ) )
		{
			ShowRemote( from, text, phrase );
		}
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowRemote( string from, string text, string phrase )
	{
		// The host shows its own notices directly, never through a guest broadcast.
		if ( !Networking.IsHost ) Show( from, text, phrase );
	}

	void Show( string from, string text, string phrase )
	{
		if ( phrase.Length > 0 )
		{
			CircuitNotice.Show( phrase );
			return;
		}

		LastShown = CircuitNotifierNotice.Show( from, text );
	}
}
