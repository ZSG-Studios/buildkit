/// <summary>One non-networked listener and ledger per host scene.</summary>
public sealed class SafeguardHost : Component, IToolActionEvents, Global.ISpawnEvents, Component.IDamageable.IEvents
{
	readonly SafeguardPhysics physics = new();
	System.IDisposable fixedHook;
	public SafeguardPhysics Physics => physics;

	protected override void OnStart()
	{
		if ( !Networking.IsHost || fixedHook != null || For( Scene ) != this ) return;
		physics.Start( Scene );
		fixedHook = Scene.AddHook( GameObjectSystem.Stage.FinishFixedUpdate, 10, PhysicsStep, "Safeguard", "Prop safety" );
	}

	void PhysicsStep()
	{
		if ( Active && Scene == Game.ActiveScene ) physics.FixedTick();
	}

	protected override void OnDestroy()
	{
		fixedHook?.Dispose();
		fixedHook = null;
		physics.Stop();
	}

	public void OnDamaging( Component.IDamageable.DamageEvent e )
	{
		if ( fixedHook != null ) physics.Damage( e );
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
	public int Seconds { get; set; } = 300;
	public int Limit { get; set; } = 8;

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
	}

	public bool TrackSpawn( GameObject root, Connection actor )
	{
		if ( !Live( actor ) || !SafeguardBuild.Safe( root, Scene ) || root.Root != root ) return false;
		if ( roots.TryGetValue( root, out var old ) ) return old.Owner == actor && old.Current( Scene, members );
		var build = new SafeguardBuild { Root = root, Owner = actor, Session = actor.Id };
		foreach ( var go in root.GetAllObjects( false ) )
		{
			if ( members.ContainsKey( go ) || !SafeguardBuild.Safe( go, Scene ) ) return false;
			var item = go.GetComponent<Ownable>( true );
			if ( item.IsValid() && item.Owner != actor ) return false;
			if ( !build.LinkLeaf( go ) ) build.Members.Add( go );
		}
		if ( !build.Members.Contains( root ) ) return false;
		build.Item = root.GetComponent<Ownable>( true );
		if ( !build.Item.IsValid() ) build.Item = Ownable.Set( root, actor );
		if ( !build.Current( Scene, members ) ) return false;
		foreach ( var go in build.Members ) members.Add( go, build );
		roots.Add( root, build );
		physics.Track( root );
		revision++;
		return true;
	}

	SafeguardBuild Lookup( GameObject go )
	{
		if ( !go.IsValid() || !members.TryGetValue( go, out var build ) ||
			go.Root != build.Root || !build.Current( Scene, members ) ) return null;
		return build;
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
		var build = Lookup( target );
		return build != null && build.Owner == caller && !build.Paid ? build.Root : null;
	}

	public void AppendGrants( Connection caller, GameObject target, List<string> lines )
	{
		if ( !Live( caller ) ) return;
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

	/// <summary>Additional veto only. Every consumer still checks stock rights at commit.</summary>
	public bool AllowsExisting( Connection caller, GameObject target, SafeguardAction action )
	{
		if ( checking ) { revision++; return false; }
		if ( !Networking.IsHost || !Scene.IsValid() || Scene.IsDestroyed || Scene != Game.ActiveScene || GameObject.IsDestroyed || !target.IsValid() || target.IsDestroyed || target.Scene != Scene ||
			(int)action < 0 || (int)action > (int)SafeguardAction.Duplicate ) return false;
		var root = target.Root;
		if ( !root.IsValid() || root.IsDestroyed || root == Scene ) return false;
		if ( members.ContainsKey( target ) || members.ContainsKey( root ) ) return Can( caller, target, action );
		// A new parent must not hide a tracked subtree.
		foreach ( var go in root.GetAllObjects( false ) )
			if ( members.ContainsKey( go ) ) return false;
		return true;
	}

	/// <summary>Explicit guest authorization only. Consumers verify the device and handle its owner separately.</summary>
	public bool AllowsKeypad( Connection caller, GameObject target ) => Can( caller, target, SafeguardAction.Keypad );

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
			if ( veto != null && veto( caller, target, (int)action ) ) return false;
			if ( caller != build.Owner )
			{
				if ( build.Paid || !SafeguardGrants.Narrow( action ) ) return false;
				var now = RealTime.Now;
				var shared = build.Shares != null && build.Shares.Allows( caller, action, now, Limit );
				if ( !shared && builders.TryGetValue( build.Owner, out var trusted ) )
					shared = trusted.Allows( caller, action, now, Limit );
				if ( !shared && (keypad || grant == null || !grant( caller, target, (int)action )) ) return false;
				// Keypad input never grants physical access to the linked assembly.
				if ( !keypad && !SafeguardLinks.Isolated( Scene, build.Root ) ) return false;
			}
			return revision == before && Live( caller ) && Lookup( target ) == build && (!keypad || Active && target.Active);
		}
		catch ( Exception ) { return false; }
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
	}

	public void OnToolAction( IToolActionEvents.ActionData e )
	{
		if ( !Networking.IsHost || e.Cancelled ) return;
		try
		{
			var before = revision;
			if ( !Live( e.Player ) || !e.Tool.IsValid() || e.Tool.Scene != Scene ||
				!e.Tool.Player.IsValid() || e.Tool.Player.Network.Owner != e.Player ||
				(admit != null && !admit( e.Player, e.Tool )) || revision != before ) e.Cancelled = true;
		}
		catch ( Exception ) { e.Cancelled = true; }
	}

	public void OnPostToolAction( IToolActionEvents.PostActionData e )
	{
		if ( !Live( e.Player ) || e.CreatedObjects == null ) return;
		foreach ( var go in e.CreatedObjects ) TrackSpawn( go, e.Player );
	}

	protected override void OnUpdate()
	{
		if ( fixedHook != null ) physics.Frame();
		var now = RealTime.Now;
		if ( now < sweep ) return;
		sweep = now + 1;
		foreach ( var owner in builders.Keys.ToArray() )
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
			if ( build.Members.Any( go => go.IsValid() && !go.IsDestroyed ) ) continue;
			roots.Remove( build.Root );
			foreach ( var go in build.Members ) members.Remove( go );
		}
	}
}
