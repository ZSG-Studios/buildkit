/// <summary>Host rules as an object: override what you need and pass it to Install. A script reload moves
/// it to the rebuilt code; delegates keep running the old code or are dropped.</summary>
public class SafeguardHostPolicy
{
	/// <summary>True vetoes the action.</summary>
	public virtual bool Deny( Connection caller, GameObject target, int action ) => false;
	/// <summary>True grants a narrow action (locks, collisions).</summary>
	public virtual bool Allow( Connection caller, GameObject target, int action ) => false;
	/// <summary>False refuses the tool.</summary>
	public virtual bool Admit( Connection caller, ToolMode tool ) => true;
}

/// <summary>One non-networked listener and ledger per host scene.</summary>
public sealed class SafeguardHost : Component, IToolActionEvents, Global.ISpawnEvents, Component.IDamageable.IEvents
{
	readonly SafeguardPhysics physics = new();
	bool running;
	public SafeguardPhysics Physics => physics;

	// On awake, inside For(), so a host game's own values set afterwards are not overwritten by the owner's file.
	protected override void OnAwake()
	{
		if ( !Networking.IsHost ) return;
		try { SafeguardRuleFile.Apply( this ); }
		catch ( Exception e ) { Log.Warning( $"Safeguard: saved rules were not applied. {e.Message}" ); }
	}

	protected override void OnStart()
	{
		if ( !Networking.IsHost || running || For( Scene ) != this ) return;
		physics.Start( Scene );
		running = true;
	}

	// An override, not a stage hook: a script reload drops a hook the engine holds.
	protected override void OnFixedUpdate()
	{
		if ( running && Scene == Game.ActiveScene ) physics.FixedTick();
	}

	protected override void OnDestroy()
	{
		running = false;
		physics.Stop();
		if ( Scene.IsValid() ) Scene.GetSystem<SafeguardStartup>()?.Arm();
	}

	public void OnDamaging( Component.IDamageable.DamageEvent e )
	{
		if ( running ) physics.Damage( e );
	}

	readonly Dictionary<GameObject, SafeguardBuild> roots = new();
	readonly Dictionary<GameObject, SafeguardBuild> members = new();
	readonly Dictionary<Connection, SafeguardGrants> builders = new();
	double sweep;
	bool checking;
	int revision;
	System.Func<Connection, GameObject, int, bool> veto;
	System.Func<Connection, GameObject, int, bool> grant;
	System.Func<Connection, ToolMode, bool> admit;
	bool vetoSet;
	bool admitSet;
	SafeguardHostPolicy policy;
	public int Seconds { get; set; } = 300;
	public int Limit { get; set; } = 8;

	/// <summary>Whether another player's lock may be opened with a Lockpick or Hackpad.</summary>
	public bool LockPicking { get; set; } = true;

	/// <summary>Whether other players' builds refuse the physgun, tool gun and carry.</summary>
	public bool Protection { get; set; } = true;

	/// <summary>The current server rules as key=value lines, with the keys SetSavedRule accepts.</summary>
	public void AppendRuleValues( List<string> lines ) => SafeguardAdminRules.AppendRules( this, lines );

	/// <summary>Set one server rule by its key, within the same bounds as Utilities. Host only.</summary>
	public bool SetSavedRule( string key, int value )
	{
		if ( !Networking.IsHost || !SafeguardAdminRules.SetRule( this, key, value ) ) return false;
		revision++;
		return true;
	}

	public static SafeguardHost For( Scene scene )
	{
		if ( !Networking.IsHost || !scene.IsValid() || scene.IsDestroyed || scene != Game.ActiveScene ) return null;
		var existing = scene.GetAllComponents<SafeguardHost>().FirstOrDefault( x => x.IsValid() && !x.GameObject.IsDestroyed );
		if ( existing != null ) return existing;
		var go = scene.CreateObject( true );
		go.Name = "Safeguard";
		go.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		go.NetworkMode = NetworkMode.Never;
		var host = go.AddComponent<SafeguardHost>();
		host.Physics.Start( scene );
		return host;
	}

	bool Live( Connection actor ) => Networking.IsHost && Scene == Game.ActiveScene &&
		!Scene.IsDestroyed && !GameObject.IsDestroyed && SafeguardGrants.Online( actor );

	/// <summary>Install host veto, additional narrow grants and tool admission as one revision.</summary>
	public void Install( System.Func<Connection, GameObject, int, bool> deny,
		System.Func<Connection, GameObject, int, bool> allow, System.Func<Connection, ToolMode, bool> tool )
	{
		revision++;
		veto = deny;
		grant = allow;
		admit = tool;
		vetoSet = deny != null;
		admitSet = tool != null;
		policy = null;
	}

	/// <summary>Install a reload-safe policy. It replaces any delegates. Null clears it.</summary>
	public void Install( SafeguardHostPolicy value )
	{
		Install( null, null, null );
		policy = value;
	}

	public bool TrackSpawn( GameObject root, Connection actor )
	{
		if ( !Register( root, actor, out var added ) ) return false;
		if ( added ) physics.Track( root );
		return true;
	}

	bool Register( GameObject root, Connection actor, out bool added )
	{
		added = false;
		if ( !Live( actor ) || !SafeguardBuild.Safe( root, Scene ) || root.Root != root ) return false;
		if ( roots.TryGetValue( root, out var old ) ) return old.Owner == actor && old.Keep( Scene, members );
		var build = new SafeguardBuild { Root = root, Owner = actor, Session = actor.Id };
		foreach ( var go in root.GetAllObjects( false ) )
		{
			if ( !SafeguardBuild.Safe( go, Scene ) )
			{
				if ( SafeguardBuild.Passing( go ) ) continue;
				return false;
			}
			// A part of the same owner's smaller build moves into this one.
			var held = members.TryGetValue( go, out var other );
			if ( held && other.Owner != actor ) return false;
			var item = go.GetComponent<Ownable>( true );
			if ( item.IsValid() && item.Owner != actor ) return false;
			if ( !build.LinkLeaf( go ) ) build.Members.Add( go );
		}
		if ( !build.Members.Contains( root ) ) return false;
		build.Item = root.GetComponent<Ownable>( true );
		if ( !build.Item.IsValid() ) build.Item = Ownable.Set( root, actor );
		if ( !build.Current( Scene, members ) ) return false;
		foreach ( var go in build.Members )
		{
			if ( members.TryGetValue( go, out var other ) )
			{
				other.Members.Remove( go );
				other.Away.Remove( go );
				build.Paid |= other.Paid;
			}
			members[go] = build;
		}
		roots.Add( root, build );
		added = true;
		revision++;
		return true;
	}

	/// <summary>A save load or map change restores objects without spawn events. Their owner is the one the
	/// game restored on the server's Ownable. A build whose owner left is forgotten and stays open.</summary>
	void Adopt( GameObject target )
	{
		if ( !Networking.IsHost || !SafeguardBuild.Safe( target, Scene ) ) return;
		var root = target.Root;
		if ( members.TryGetValue( target, out var build ) || members.TryGetValue( root, out build ) )
		{
			if ( SafeguardGrants.Online( build.Owner ) ) return;
			revision++;
			roots.Remove( build.Root );
			build.Forget( members );
		}
		var item = root.GetComponent<Ownable>( true );
		var owner = item.IsValid() ? item.Owner : null;
		if ( owner != null ) Register( root, owner, out _ );
	}

	SafeguardBuild Lookup( GameObject go )
	{
		if ( !go.IsValid() || !members.TryGetValue( go, out var build ) && !members.TryGetValue( go.Root, out build ) ) return null;
		// A new part is not a member until the record has been built again.
		if ( !build.Keep( Scene, members ) )
		{
			Explain( build );
			return null;
		}
		if ( go.Root != build.Root ||
			!members.TryGetValue( go, out var mine ) || mine != build ) return null;
		return build;
	}

	// The one refusal the owner cannot work out alone.
	void Explain( SafeguardBuild build )
	{
		if ( !build.LooseBody || !Live( build.Owner ) || RealTime.Now < build.Told ) return;
		build.Told = RealTime.Now + 5;
		Notices.SendLocalizedNotice( build.Owner, "block", Color.Red, "#safeguard.page.loose_body", new Dictionary<string, string>(), 6 );
	}

	public Connection Owner( GameObject go )
	{
		var build = Lookup( go );
		return build != null && Live( build.Owner ) ? build.Owner : null;
	}

	/// <summary>Only an active owner's unpaid root is selectable in Utilities.</summary>
	public GameObject ShareTarget( Connection caller, GameObject target )
	{
		if ( !Live( caller ) ) return null;
		Adopt( target );
		var build = Lookup( target );
		return build != null && build.Owner == caller && !build.Paid ? build.Root : null;
	}

	public void AppendGrants( Connection caller, GameObject target, List<string> lines )
	{
		if ( !Live( caller ) ) return;
		Adopt( target );
		var now = RealTime.Now;
		if ( builders.TryGetValue( caller, out var trusted ) ) trusted.Append( lines, "trust", now, Limit );
		var build = Lookup( target );
		if ( build != null && build.Owner == caller && !build.Paid ) build.Shares?.Append( lines, "prop", now, Limit );
	}

	/// <summary>Trim now so raising the cap cannot revive entries before the periodic sweep.</summary>
	public void ApplyLimit( int limit )
	{
		if ( !Networking.IsHost || limit < 0 || limit > 64 ) return;
		revision++;
		Limit = limit;
		var now = RealTime.Now;
		foreach ( var table in builders.Values ) table.Refresh( now, limit );
		foreach ( var build in roots.Values ) build.Shares?.Refresh( now, limit );
	}

	public bool MarkPaid( GameObject go )
	{
		var build = Lookup( go );
		if ( build == null || !Live( build.Owner ) ) return false;
		revision++;
		build.Paid = true;
		build.Shares = null;
		return true;
	}

	public bool SetGrant( Connection caller, GameObject target, Connection recipient, SafeguardAction action, bool allow )
	{
		if ( !Live( caller ) || recipient == caller || !SafeguardGrants.Narrow( action ) ) return false;
		Adopt( target );
		var build = Lookup( target );
		if ( build == null || build.Owner != caller || build.Paid ) return false;
		revision++;
		if ( build.Shares == null ) build.Shares = new SafeguardGrants();
		return build.Shares.Change( recipient, action, allow, RealTime.Now, Seconds, Limit );
	}

	public bool Trust( Connection caller, Connection recipient, SafeguardAction action, bool allow )
	{
		if ( !Live( caller ) || recipient == caller || !SafeguardGrants.Narrow( action ) ) return false;
		revision++;
		if ( !builders.TryGetValue( caller, out var shares ) )
		{
			shares = new SafeguardGrants();
			builders.Add( caller, shares );
		}
		return shares.Change( recipient, action, allow, RealTime.Now, Seconds, Limit );
	}

	public void RevokeAll( Connection caller )
	{
		if ( !Live( caller ) ) return;
		revision++;
		builders.Remove( caller );
		foreach ( var build in roots.Values )
			if ( build.Owner == caller ) build.Shares = null;
	}

	bool Granted( Connection caller, GameObject target, int action ) =>
		policy != null ? policy.Allow( caller, target, action ) : grant != null && grant( caller, target, action );

	/// <summary>Additional veto only. Every consumer still checks stock rights at commit.</summary>
	public bool AllowsExisting( Connection caller, GameObject target, SafeguardAction action )
	{
		if ( checking ) { revision++; return false; }
		if ( !Networking.IsHost || !Scene.IsValid() || Scene.IsDestroyed || Scene != Game.ActiveScene || GameObject.IsDestroyed || !target.IsValid() || target.IsDestroyed || target.Scene != Scene ||
			(int)action < 0 || (int)action > (int)SafeguardAction.Duplicate ) return false;
		var root = target.Root;
		if ( !root.IsValid() || root.IsDestroyed || root == Scene ) return false;
		Adopt( target );
		if ( members.ContainsKey( target ) || members.ContainsKey( root ) ) return Can( caller, target, action );
		// A new parent must not hide a tracked subtree.
		foreach ( var go in root.GetAllObjects( false ) )
			if ( members.ContainsKey( go ) ) return false;
		// Something that could not join the ledger still belongs to its owner.
		var item = target.Components.Get<Ownable>( FindMode.Enabled | FindMode.Disabled | FindMode.InSelf | FindMode.InAncestors );
		if ( item.IsValid() && item.Owner is { } owner && owner != caller ) return false;
		return true;
	}

	/// <summary>Explicit guest authorization only. Consumers verify the device and handle its owner separately.</summary>
	public bool AllowsKeypad( Connection caller, GameObject target ) => Can( caller, target, SafeguardAction.Keypad );

	bool failed;

	public bool Can( Connection caller, GameObject target, SafeguardAction action )
	{
		if ( checking ) { revision++; return false; }
		if ( !Live( caller ) || (int)action < (int)SafeguardAction.Edit || (int)action > (int)SafeguardAction.Keypad ) return false;
		checking = true;
		var before = revision;
		try
		{
			var build = Lookup( target );
			if ( build == null || build.Paid && (action == SafeguardAction.Delete || action == SafeguardAction.Duplicate) ) return false;
			var keypad = action == SafeguardAction.Keypad;
			if ( keypad && (caller == build.Owner || build.Paid || build.Root != target || !target.Active || !Active) ) return false;
			// A veto that was installed and then lost refuses.
			if ( vetoSet && veto == null ) return false;
			// Only a callback can change the build between the lookup above and the answer.
			var asked = veto != null || policy != null || caller != build.Owner;
			if ( veto != null && veto( caller, target, (int)action ) ) return false;
			if ( policy != null && policy.Deny( caller, target, (int)action ) ) return false;
			if ( caller != build.Owner )
			{
				if ( build.Paid || !SafeguardGrants.Narrow( action ) ) return false;
				var now = RealTime.Now;
				var shared = build.Shares != null && build.Shares.Allows( caller, action, now, Limit );
				if ( !shared && builders.TryGetValue( build.Owner, out var trusted ) )
					shared = trusted.Allows( caller, action, now, Limit );
				if ( !shared && (keypad || !Granted( caller, target, (int)action )) ) return false;
				// Keypad input never grants physical access to the linked assembly.
				if ( !keypad && !SafeguardLinks.Isolated( Scene, build.Root ) ) return false;
			}
			return revision == before && Live( caller ) && (!asked || Lookup( target ) == build) && (!keypad || Active && target.Active);
		}
		catch ( Exception e )
		{
			// Still refused. Said once: the physgun asks every physics step.
			if ( !failed ) Log.Warning( e, "Safeguard: a permission check failed, so it refused." );
			failed = true;
			return false;
		}
		finally { checking = false; }
	}

	public void OnSpawn( Global.ISpawnEvents.SpawnData e )
	{
		if ( Networking.IsHost && e.Player != null && !Live( e.Player ) ) e.Cancelled = true;
	}

	public void OnPostSpawn( Global.ISpawnEvents.PostSpawnData e )
	{
		if ( !Networking.IsHost || e.Objects == null ) return;
		foreach ( var go in e.Objects )
		{
			physics.Track( go );
			TrackSpawn( go, e.Player );
		}
		SafeguardProtectionHost.Mark( Scene, Protection );
	}

	public void OnToolAction( IToolActionEvents.ActionData e )
	{
		if ( !Networking.IsHost || e.Cancelled ) return;
		try
		{
			var before = revision;
			if ( !Live( e.Player ) || !e.Tool.IsValid() || e.Tool.Scene != Scene ||
				!e.Tool.Player.IsValid() || e.Tool.Player.Network.Owner != e.Player ||
				(admitSet && admit == null) || (admit != null && !admit( e.Player, e.Tool )) ||
				(policy != null && !policy.Admit( e.Player, e.Tool )) || revision != before ) e.Cancelled = true;
			else if ( Protection && !SafeguardProtectionHost.Aimed( e.Player, e.Tool ) ) e.Cancelled = true;		}
		catch ( Exception ) { e.Cancelled = true; }
	}

	public void OnPostToolAction( IToolActionEvents.PostActionData e )
	{
		if ( !Live( e.Player ) || e.CreatedObjects == null ) return;
		if ( Protection ) SafeguardProtectionHost.Unjoin( e.Player, e.CreatedObjects );
		foreach ( var go in e.CreatedObjects ) if ( go.IsValid() ) TrackSpawn( go, e.Player );
		SafeguardProtectionHost.Mark( Scene, Protection );
	}

	protected override void OnUpdate()
	{
		Scene.GetSystem<SafeguardStartup>()?.Rest();
		if ( running ) physics.Frame();
		SafeguardPhysicsTags.Flush();
		var now = RealTime.Now;
		if ( now < sweep ) return;
		sweep = now + 1;
		// A host already alive when a reload brought new code has not run OnStart under it.
		if ( !running ) OnStart();
		// A script reload drops the published delegate, so publish a fresh one.
		new SafeguardKeypad().Publish();
		new SafeguardProtectionHost().Bind();
		SafeguardProtectionHost.Mark( Scene, Protection );		foreach ( var owner in builders.Keys.ToArray() )
		{
			if ( !Live( owner ) ) builders.Remove( owner );
			else builders[owner].Refresh( now, Limit );
		}
		foreach ( var build in roots.Values.ToArray() )
		{
			if ( build.Root.IsValid() && !build.Root.IsDestroyed )
			{
				build.Shares?.Refresh( now, Limit );
				continue;
			}
			if ( build.Members.Concat( build.Away ).Any( go => go.IsValid() && !go.IsDestroyed ) ) continue;
			roots.Remove( build.Root );
			build.Forget( members );
		}
	}
}
