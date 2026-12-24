/// <summary>Exercise Safeguard's host event boundary using the installed Buildkit modes.
/// The event data is synthetic. No player input or changes to the live listener are needed.</summary>
public static class BuildkitSafeguardTests
{
	static System.Func<Connection, GameObject, bool> Provider()
		=> Game.Scripting.Globals.Get<System.Func<Connection, GameObject, bool>>( "buildkit.safeguard.v1.keypad", null );

	static void InstalledGuards( BuildkitCheck check, Scene scene, Connection actor )
	{
		var hosts = scene.GetAllComponents<SafeguardHost>()
			.Where( host => host.IsValid() && host.Active && !host.GameObject.IsDestroyed ).ToList();
		check.Equal( 1, hosts.Count, "Play startup has one live Safeguard host" );
		check.True( CircuitBuildGuard.Rule() is not null && BlueprintBuildGuard.Rule() is not null &&
			StackBuildGuard.Rule() is not null && AlignBuildGuard.Rule() is not null,
			"Play startup installed all four build guard callbacks" );
		// An override replaces the installed rule and outlives Play, so one left behind would answer for Safeguard.
		check.True( CircuitBuildGuard.Current() is null && BlueprintBuildGuard.Current() is null &&
			StackBuildGuard.Current() is null && AlignBuildGuard.Current() is null,
			"No temporary override is left on a build guard" );
		if ( hosts.Count != 1 ) return;

		var host = hosts[0];
		var root = scene.CreateObject( true );
		try
		{
			CheckGuards( check, host, actor, root, false, true, "untracked root permits edit" );
			check.True( host.TrackSpawn( root, actor ), "Register the test root in the live ledger" );
			CheckGuards( check, host, null, root, false, false, "tracked root denies missing caller" );
			check.True( host.MarkPaid( root ), "Mark the tracked test root paid" );
			CheckGuards( check, host, actor, root, false, true, "paid root permits owner edit" );
			CheckGuards( check, host, actor, root, true, false, "paid root denies owner duplicate" );
		}
		finally
		{
			if ( root.IsValid() ) root.DestroyImmediate();
		}
	}

	static void CheckGuards( BuildkitCheck check, SafeguardHost host, Connection actor, GameObject root,
		bool duplicate, bool expected, string label )
	{
		var live = host.AllowsExisting( actor, root, duplicate ? SafeguardAction.Duplicate : SafeguardAction.Edit );
		check.True( live == expected, "Live host " + label );
		check.True( CircuitBuildGuard.Allows( actor, root, duplicate ) == live, "Circuit guard agrees when " + label );
		check.True( BlueprintBuildGuard.Allows( actor, root, duplicate ) == live, "Blueprint guard agrees when " + label );
		check.True( StackBuildGuard.Allows( actor, root, duplicate ) == live, "Stack guard agrees when " + label );
		check.True( AlignBuildGuard.Allows( actor, root, duplicate ) == live, "Align guard agrees when " + label );
	}

	static void Keypad( BuildkitCheck check, Connection actor )
	{
		var host = SafeguardHost.For( Game.ActiveScene );
		var provider = Provider();
		check.True( provider is not null, "Safeguard publishes the automatic keypad grant provider" );
		var root = new GameObject( false, "buildkit_test_keypad_permission" );
		try
		{
			var pad = root.AddComponent<CircuitKeypad>();
			pad.CatalogId = "input.keypad";
			root.Enabled = true;
			check.True( !CircuitKeypadAccess.Allows( actor, root ), "Unowned pad grants no automatic entry" );
			check.True( host.TrackSpawn( root, actor ), "Register exact pad" );
			check.True( CircuitKeypadAccess.Allows( actor, root ) && provider?.Invoke( actor, root ) == false,
				"Owner uses Circuit owner path without a delegated grant" );
			check.True( !CircuitKeypadAccess.Allows( null, root ) && provider?.Invoke( null, root ) == false, "Missing keypad user" );
			Ownable.Set( root, null );
			check.True( !CircuitKeypadAccess.Allows( actor, root ), "Stale keypad owner" );
		}
		finally
		{
			if ( root.IsValid() ) root.DestroyImmediate();
		}

		// A private clock and grant table exercise precise deadlines on a solo host.
		var grants = new SafeguardGrants();
		const SafeguardAction key = SafeguardAction.Keypad;
		check.True( grants.Change( actor, SafeguardAction.AxisLocks, true, 1, 20, 1 ) &&
			grants.Change( actor, SafeguardAction.Collisions, true, 1, 20, 1 ) &&
			!grants.Allows( actor, key, 1, 1 ), "Ordinary grants do not authorize keypad use" );
		check.True( grants.Change( actor, key, true, 2, 5, 1 ) && grants.Allows( actor, key, 3, 1 ) &&
			!grants.Allows( actor, SafeguardAction.Edit, 3, 1 ), "Keypad approval is separate from editing" );
		check.True( grants.Change( actor, key, false, 3, 5, 1 ) && !grants.Allows( actor, key, 3, 1 ) &&
			grants.Allows( actor, SafeguardAction.AxisLocks, 3, 1 ), "Keypad revoke preserves other permissions" );
		check.True( grants.Change( actor, key, true, 4, 5, 1 ) && grants.Allows( actor, key, 8, 1 ) &&
			!grants.Allows( actor, key, 9, 1 ), "Keypad grant expires at deadline" );
	}

	/// <summary>Run with a second connected player on a disposable host with no pre-existing trust.</summary>
	public static string RunKeypadPeer()
	{
		var owner = Connection.Local;
		var peer = Connection.All.FirstOrDefault( x => x != owner );
		if ( !Networking.IsHost || owner is null || peer is null ) return "Expected a listen host and another player";
		var check = new BuildkitCheck();
		var host = SafeguardHost.For( Game.ActiveScene );
		var provider = Provider();
		if ( provider is null ) return "Missing automatic Safeguard keypad provider";
		if ( CircuitKeypadAccess.Current() is not null ) return "Expected automatic keypad provider without an override";
		var root = new GameObject( false, "buildkit_test_keypad_peer" );
		var other = new GameObject( false, "buildkit_test_keypad_other" );
		try
		{
			root.AddComponent<CircuitKeypad>().CatalogId = "input.keypad";
			root.Enabled = true;
			other.AddComponent<CircuitKeypad>().CatalogId = "input.keypad";
			other.Enabled = true;
			check.True( host.TrackSpawn( root, owner ) && host.TrackSpawn( other, owner ), "Register both pads" );
			check.True( host.SetGrant( owner, root, peer, SafeguardAction.AxisLocks, true ) &&
				!provider( peer, root ) && !CircuitKeypadAccess.Allows( peer, root ), "Axis permission alone cannot auto-enter" );
			check.True( host.SetGrant( owner, root, peer, SafeguardAction.Keypad, true ) &&
				provider( peer, root ) && CircuitKeypadAccess.Allows( peer, root ) && !host.Can( peer, root, SafeguardAction.Edit ),
				"Only the approved peer gets automatic entry without edit access" );
			check.True( !provider( peer, other ) && !CircuitKeypadAccess.Allows( peer, other ), "Approval is scoped to one pad" );
			check.True( host.SetGrant( owner, root, peer, SafeguardAction.Keypad, false ) &&
				!provider( peer, root ) && !CircuitKeypadAccess.Allows( peer, root ), "Revocation reaches Circuit immediately" );
			return check.Result();
		}
		finally
		{
			if ( other.IsValid() ) other.DestroyImmediate();
			if ( root.IsValid() ) root.DestroyImmediate();
		}
	}

	public static string Run()
	{
		var check = new BuildkitCheck();
		var scene = Game.ActiveScene;
		var player = Player.FindLocalPlayer();
		var actor = Connection.Local;
		if ( !Networking.IsHost || !player.IsValid() || actor == null ) return "Expected solo host";
		InstalledGuards( check, scene, actor );
		var gun = player.GameObject.Components.Get<Toolgun>( FindMode.EverythingInSelfAndDescendants );
		if ( !gun.IsValid() ) return "Expected the local player's toolgun";
		gun.CreateToolComponents();
		var modes = gun.Components.GetAll<ToolMode>( FindMode.EverythingInSelf ).Where( mode =>
			mode is AlignTool || mode is BlueprintTool || mode is StackTool ||
			mode is CircuitWireTool || mode is CircuitSpawnTool || mode is CircuitGateTool ||
			mode is CircuitChipTool || mode is CircuitDoorTool ).ToList();
		check.Equal( 8, modes.Count, "All eight Buildkit modes" );
		Keypad( check, actor );
		var holder = scene.CreateObject( true );
		var root = scene.CreateObject( true );
		try
		{
			var guard = holder.AddComponent<SafeguardHost>();
			foreach ( var tool in modes )
			{
				var action = new IToolActionEvents.ActionData { Tool = tool, Player = actor, Input = ToolInput.Primary };
				guard.Install( null, null, ( who, mode ) => who == actor && mode == tool );
				guard.OnToolAction( action );
				check.True( !action.Cancelled, "Admit the player's own mode" );
				guard.Install( null, null, ( who, mode ) => false );
				guard.OnToolAction( action );
				check.True( action.Cancelled, "Host veto" );
				guard.Install( null, null, null );
				guard.OnToolAction( action );
				check.True( action.Cancelled, "Respect an earlier veto" );
			}

			var post = new IToolActionEvents.PostActionData
			{
				Player = actor, Tool = modes.First( x => x is StackTool ), Input = ToolInput.Primary,
				CreatedObjects = new List<GameObject> { root }
			};
			guard.OnPostToolAction( post );
			check.True( guard.Owner( root ) == actor && OwnableExtensions.HasAccess( root, actor ), "Post action registers the root" );
			check.True( guard.MarkPaid( root ), "Mark paid" );
			guard.OnPostToolAction( post );
			check.True( !guard.Can( actor, root, SafeguardAction.Duplicate ), "A duplicate notification cannot reset paid state" );
		}
		finally
		{
			root.Destroy();
			holder.Destroy();
		}
		return check.Result();
	}
}
