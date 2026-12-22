/// <summary>Real native leaves and child hits, independent of the timed tool's admission tests.</summary>
public sealed class AccessMappedDoorTests
{
	static readonly AccessMappedDoorTests test = new();
	GameObject map, wall, leaf, hit;
	Sandbox.Mapping.Door door, other;
	Player owner;
	int attempts;

	public static string Run() => test.Step();

	public static void Cleanup()
	{
		if ( test.map.IsValid() ) test.map.DestroyImmediate();
		test.map = test.wall = test.leaf = test.hit = null;
		test.door = test.other = null;
		test.owner = null;
		test.attempts = 0;
	}

	string Step()
	{
		var player = Player.FindLocalPlayer();
		if ( !Networking.IsHost || Connection.All.Count() != 1 || !player.IsValid() ) return "requires disposable solo host";
		var hooks = AccessMapPolicy.State();
		if ( attempts == 0 )
		{
			owner = player;
			map = new GameObject( false, "access_test_mapped_group" );
			map.WorldPosition = player.WorldPosition + Vector3.Up * 900f;
			map.Tags.Add( "world" );
			wall = new GameObject( map, true, "static_wall" );
			wall.AddComponent<BoxCollider>();
			leaf = new GameObject( map, true, "leaf" );
			hit = new GameObject( leaf, true, "trace_child" );
			hit.AddComponent<BoxCollider>();
			door = leaf.AddComponent<Sandbox.Mapping.Door>();
			var sibling = new GameObject( map, true, "sibling" );
			other = sibling.AddComponent<Sandbox.Mapping.Door>();
			door.StartOpen = false;
			other.StartOpen = false;
			door.IsUsable = true;
			other.IsUsable = true;
			map.Enabled = true;
			attempts++;
			return "WAIT";
		}
		if ( owner != player || !map.IsValid() || map.Scene != Game.ActiveScene ||
			!door.IsValid() || !other.IsValid() || !door.Active || !other.Active ) return "mapped fixture changed";

		// Native state may initially be Open. Close once after startup and observe real completion.
		if ( attempts == 1 )
		{
			if ( door.State == Sandbox.Mapping.Door.DoorState.Open ) door.Close();
			if ( other.State == Sandbox.Mapping.Door.DoorState.Open ) other.Close();
		}
		if ( door.State != Sandbox.Mapping.Door.DoorState.Closed || other.State != Sandbox.Mapping.Door.DoorState.Closed )
		{
			attempts++;
			if ( attempts >= 90 ) return $"native doors failed to settle: {door.State}, {other.State}";
			return "WAIT";
		}

		var check = new AccessMapAssertions();
		var supported = hooks.Supported;
		var allowed = hooks.Allowed;
		var act = hooks.Act;
		hooks.Supported = null;
		hooks.Allowed = null;
		hooks.Act = null;
		try
		{
			door.IsLocked = true;
			other.IsLocked = true;
			var actor = player.GameObject;
			var before = leaf.WorldTransform;
			check.True( AccessMappedDoor.Resolve( hit ) == leaf && AccessMappedDoor.Resolve( leaf ) == leaf,
				"child and direct hits resolve the exact native leaf" );
			check.True( AccessMappedDoor.Resolve( wall ) is null && AccessMappedDoor.Resolve( map ) is null &&
				!AccessMappedDoor.Unlock( map, actor ) && !AccessMappedDoor.Unlock( hit, actor ), "never act on world or collider" );
			check.True( AccessMappedDoor.Locked( leaf ), $"requires closed locked leaf: {door.State}, locked={door.IsLocked}" );
			check.True( AccessServer.MatchesLeaf( hit, leaf, door.Id ) && AccessServer.MatchesLeaf( leaf, leaf, door.Id ),
				"fitted hardware may share the exact locked native leaf" );
			check.True( !AccessServer.MatchesLeaf( wall, leaf, Guid.Empty ) &&
				!AccessServer.MatchesLeaf( wall, leaf, door.Id ), "wall hit cannot select a fitted leaf" );
			check.True( !AccessServer.MatchesLeaf( hit, map, door.Id ) && !AccessServer.MatchesLeaf( hit, other.GameObject, door.Id ) &&
				!AccessServer.MatchesLeaf( hit, leaf, other.Id ) && !AccessServer.MatchesLeaf( hit, leaf, Guid.Empty ),
				"refuse shared roots, siblings and changed native identity" );
			check.True( !AccessMappedDoor.Unlock( leaf, null ), "null actor refused" );
			check.True( !AccessMappedDoor.Unlock( leaf, wall ), "non-player refused" );
			door.IsUsable = false;
			check.True( !AccessServer.MatchesLeaf( hit, leaf, Guid.Empty ), "unusable leaf cannot masquerade as fitted prop" );
			check.True( AccessMappedDoor.Resolve( hit ) is null && !AccessMappedDoor.Unlock( leaf, actor ), "nonusable door" );
			door.IsUsable = true;
			door.LinkedDoor = other;
			check.True( !AccessServer.MatchesLeaf( hit, leaf, door.Id ), "linked leaf cannot use fitted adapter" );
			check.True( AccessMappedDoor.Resolve( hit ) is null && !AccessMappedDoor.Unlock( leaf, actor ), "linked leaf" );
			door.LinkedDoor = null;
			other.LinkedDoor = door;
			check.True( !AccessMappedDoor.Unlock( leaf, actor ), "one-way incoming link" );
			other.LinkedDoor = null;
			var nested = new GameObject( leaf, true, "nested" );
			nested.AddComponent<Sandbox.Mapping.Door>().IsUsable = true;
			check.True( AccessMappedDoor.Resolve( nested ) is null, "two native leaves along one hit path are ambiguous" );
			check.True( !AccessServer.MatchesLeaf( nested, leaf, door.Id ), "ambiguous hierarchy cannot use fitted adapter" );
			var game = new AccessMappedDoorGame { Door = door };
			hooks.Supported = game.Supports;
			hooks.Act = game.Act;
			check.True( !AccessMappedDoor.Allowed( leaf, actor ) && !AccessMappedDoor.Unlock( leaf, actor ),
				"claimed leaf never falls back to local host when permission is missing" );
			hooks.Allowed = game.Allowed;
			hooks.Act = null;
			check.True( !AccessMappedDoor.Allowed( leaf, actor ) && !AccessMappedDoor.Unlock( leaf, actor ) &&
				door.IsLocked, "missing game execution refuses both phases" );
			hooks.Act = game.Act;
			check.True( AccessMappedDoor.Allowed( leaf, actor ) && game.Calls == 0 && door.IsLocked,
				"admission only asks permission" );
			var restore = AccessGameItems.Restrict( new[] { "lockpick" } );
			try
			{
				check.True( !AccessMappedDoor.Allowed( leaf, actor ) && !AccessMappedDoor.Unlock( leaf, actor ) &&
					game.Calls == 0 && door.IsLocked, "disabled lockpick cannot use the direct map adapter" );
			}
			finally { restore(); }
			hooks.Allowed = ( root, who, action ) =>
			{
				var release = AccessGameItems.Restrict( new[] { "lockpick" } );
				try { return game.Allowed( root, who, action ); }
				finally { release(); }
			};
			check.True( !AccessMappedDoor.Unlock( leaf, actor ) && game.Calls == 0 && door.IsLocked,
				"permission callback cannot carry approval across a restriction change" );
			hooks.Allowed = game.Allowed;
			game.Grant = false;
			check.True( !AccessMappedDoor.Unlock( leaf, actor ) && game.Calls == 0 && door.IsLocked,
				"revocation before completion prevents dispatch" );
			game.Grant = true;
			for ( var mode = 0; mode < 3; mode++ )
			{
				game.Mode = mode;
				check.True( !AccessMappedDoor.Unlock( leaf, actor ) && game.Calls == mode + 1 && door.IsLocked &&
					other.IsLocked, "denied, throwing or ineffective game action leaves native locks alone " + mode );
			}
			game.Mode = 3;
			check.True( AccessMappedDoor.Unlock( leaf, actor ) && game.Calls == 4 && !door.IsLocked &&
				other.IsLocked, "game alone unlocks the exact claimed leaf" );
			door.IsLocked = true;
			hooks.Supported = null;
			hooks.Allowed = null;
			hooks.Act = null;
			check.True( AccessMappedDoor.Unlock( leaf, actor ) && !door.IsLocked && !AccessMappedDoor.Locked( leaf ) &&
				!AccessMappedDoor.Unlock( leaf, actor ) && other.IsLocked, "only one successful unlock on the addressed leaf" );
			check.Near( before.Position, leaf.WorldPosition, 0.001f, "unlock leaves position unchanged" );
			check.Near( before.Rotation.Forward, leaf.WorldRotation.Forward, 0.001f, "unlock leaves rotation unchanged" );
		}
		finally
		{
			hooks.Supported = supported;
			hooks.Allowed = allowed;
			hooks.Act = act;
			Cleanup();
		}
		return check.Result();
	}
}

public sealed class AccessMappedDoorGame
{
	public Sandbox.Mapping.Door Door;
	public bool Grant = true;
	public int Calls;
	public int Mode;
	public bool Supports( GameObject root ) => root == Door.GameObject;
	public bool Allowed( GameObject root, Connection caller, string action ) =>
		Grant && Supports( root ) && caller == Connection.Local && action == "unlock";
	public bool Act( GameObject root, Connection caller, string action )
	{
		Calls++;
		if ( !Allowed( root, caller, action ) || !Door.IsLocked || Mode == 0 ) return false;
		if ( Mode == 1 ) throw new System.InvalidOperationException( "mapped door fixture" );
		if ( Mode == 3 ) Door.IsLocked = false;
		return true;
	}
}

public sealed class AccessMapAssertions
{
	readonly List<string> errors = new();
	public void True( bool condition, string message ) { if ( !condition ) errors.Add( message ); }
	public void Near( Vector3 a, Vector3 b, float tolerance, string message ) => True( a.Distance( b ) < tolerance, message );
	public string Result() => string.Join( "; ", errors );
}
