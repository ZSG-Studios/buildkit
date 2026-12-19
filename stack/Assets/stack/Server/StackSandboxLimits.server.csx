/// <summary>
/// Sandbox's own per-player limits (props, explosives, ragdolls, constraints), checked for a whole
/// stack before it is queued. Sandbox checks a tool action against them before it runs, but only for
/// the tools it knows, and a stack places many objects from one action, so without this a player near
/// a limit could pass it by a whole stack. The rules mirror Sandbox's LimitsSystem: they apply only in
/// multiplayer, never to the host, a limit below zero is off, and the counts are the player's
/// <see cref="PlayerData.SpawnCounts"/>, which the host updates as each step of a stack places copies.
/// A running stack checks the room left again before every step (<see cref="Room"/>).
/// </summary>
public static class StackSandboxLimits
{
	/// <summary>
	/// Sandbox's count key (and phrase) for props.
	/// </summary>
	public const string Props = "#limit.props";

	/// <summary>
	/// Sandbox's count key (and phrase) for explosive props.
	/// </summary>
	public const string Explosives = "#limit.explosives";

	/// <summary>
	/// Sandbox's count key (and phrase) for ragdolls (props with more than one physics part).
	/// </summary>
	public const string Ragdolls = "#limit.ragdolls";

	/// <summary>
	/// Sandbox's count key (and phrase) for constraints (objects tagged "constraint").
	/// </summary>
	public const string Constraints = "#limit.constraints";

	/// <summary>
	/// Whether Sandbox's limits apply to <paramref name="caller"/>: a multiplayer game and not the host.
	/// </summary>
	public static bool Applies( Connection caller )
	{
		if ( caller is null ) return false;

		var rule = StackServerHost.State().SandboxLimitsApply;
		if ( rule is not null ) return rule( caller );

		return !caller.IsHost && Networking.IsActive && Networking.MaxPlayers > 1;
	}

	/// <summary>
	/// Counts <paramref name="copies"/> toward <paramref name="owner"/>'s Sandbox limits as soon as they
	/// are placed (the host calls it once per step of a stack), so Sandbox's limits see a long stack's
	/// copies while it is still running, not only when its post tool action fires at the end. Sandbox
	/// skips objects it already counted, so the post tool action doesn't count them again, and it ignores
	/// this outside multiplayer, as it does for every count. <paramref name="copies"/> is read at once,
	/// never kept.
	/// </summary>
	public static void Count( Connection owner, List<GameObject> copies )
	{
		if ( owner is null || copies is null || copies.Count == 0 ) return;

		var counter = StackServerHost.State().CountCopies;
		if ( counter is not null )
		{
			counter( owner, copies );
			return;
		}

		Track( owner, copies );
	}

	/// <summary>
	/// Hands <paramref name="copies"/> to Sandbox's LimitsSystem as <paramref name="owner"/>'s spawns (what its
	/// post tool action listener does). Kept apart from <see cref="Count"/> so the tests' override never
	/// binds Sandbox's internal system: scripts can't read <c>LimitsSystem.Current</c>, but can find it with
	/// <c>GetSystem</c>.
	/// </summary>
	public static void Track( Connection owner, List<GameObject> copies )
	{
		if ( owner is null || copies is null || copies.Count == 0 ) return;

		var scene = copies[0].IsValid() ? copies[0].Scene : Game.ActiveScene;
		scene?.GetSystem<LimitsSystem>()?.TrackNow( owner, copies );
	}

	/// <summary>
	/// Null when <paramref name="caller"/> has room under Sandbox's limits for every object the stack of
	/// <paramref name="source"/> would create, or the first limit it would pass.
	/// </summary>
	public static StackRefusal Check( Connection caller, GameObject source, StackRequest request )
		=> Check( caller, source, request, request.Count );

	/// <summary>
	/// <see cref="Check(Connection, GameObject, StackRequest)"/> for <paramref name="copies"/> copies of
	/// <paramref name="request"/> instead of its whole count.
	/// </summary>
	public static StackRefusal Check( Connection caller, GameObject source, StackRequest request, int copies )
		=> Applies( caller ) ? Fits( PlayerData.For( caller ), source, request, copies ) : null;

	/// <summary>
	/// How many of the next <paramref name="wanted"/> copies still fit <paramref name="caller"/>'s Sandbox
	/// limits right now (all of them when the limits don't apply). A running stack asks before each
	/// step, because the player may have spawned other things since it started.
	/// </summary>
	public static int Room( Connection caller, GameObject source, StackRequest request, int wanted )
	{
		if ( wanted <= 0 ) return 0;
		if ( !Applies( caller ) ) return wanted;

		return RoomIn( PlayerData.For( caller ), source, request, wanted );
	}

	/// <summary>
	/// <see cref="Room"/> against one player's counts (none: no room) and Sandbox's current maximums.
	/// </summary>
	public static int RoomIn( PlayerData data, GameObject source, StackRequest request, int wanted )
	{
		if ( wanted <= 0 ) return 0;

		var model = source.IsValid() ? source.GetComponent<Prop>()?.Model : null;
		var room = wanted;
		room = Math.Min( room, RowRoom( data, Props, LimitsSystem.MaxPropsPerPlayer, 1, wanted ) );
		if ( IsExplosive( model ) ) room = Math.Min( room, RowRoom( data, Explosives, LimitsSystem.MaxExplosivesPerPlayer, 1, wanted ) );
		if ( IsRagdoll( model ) ) room = Math.Min( room, RowRoom( data, Ragdolls, LimitsSystem.MaxRagdolls, 1, wanted ) );
		room = Math.Min( room, RowRoom( data, Constraints, LimitsSystem.MaxConstraints, ConstraintsPerCopy( request ), wanted ) );
		return Math.Max( 0, room );
	}

	/// <summary>
	/// How many copies, each bringing <paramref name="perCopy"/> objects of <paramref name="category"/>,
	/// fit under <paramref name="max"/> (below zero: no limit, <paramref name="wanted"/>).
	/// </summary>
	static int RowRoom( PlayerData data, string category, int max, int perCopy, int wanted )
	{
		if ( max < 0 || perCopy <= 0 ) return wanted;

		var used = data is null ? max : Used( data, category );
		return Math.Max( 0, max - used ) / perCopy;
	}

	/// <summary>
	/// The check itself, against one player's counts (none: no room, as Sandbox treats a player it has
	/// no data for) and Sandbox's current maximums.
	/// </summary>
	public static StackRefusal Fits( PlayerData data, GameObject source, StackRequest request )
		=> Fits( data, source, request, request.Count );

	/// <summary>
	/// <see cref="Fits(PlayerData, GameObject, StackRequest)"/> for <paramref name="count"/> copies.
	/// </summary>
	public static StackRefusal Fits( PlayerData data, GameObject source, StackRequest request, int count )
	{
		var model = source.GetComponent<Prop>()?.Model;

		return Row( data, Props, LimitsSystem.MaxPropsPerPlayer, count )
			?? Row( data, Explosives, LimitsSystem.MaxExplosivesPerPlayer, IsExplosive( model ) ? count : 0 )
			?? Row( data, Ragdolls, LimitsSystem.MaxRagdolls, IsRagdoll( model ) ? count : 0 )
			?? Row( data, Constraints, LimitsSystem.MaxConstraints, count * ConstraintsPerCopy( request ) );
	}

	/// <summary>
	/// How many constraint objects each copy brings: one for a weld, one for a no-collide, except that a
	/// chain weld already stops the pair colliding, so chain mode makes no separate no-collide.
	/// </summary>
	public static int ConstraintsPerCopy( StackRequest request )
		=> (request.Weld == StackWeld.None ? 0 : 1) + (request.NoCollide && request.Weld != StackWeld.Chain ? 1 : 0);

	/// <summary>
	/// Null when <paramref name="adding"/> more fit under <paramref name="max"/> with <paramref name="used"/>
	/// already placed (a max below zero is no limit), or a refusal naming the limit and the room left.
	/// </summary>
	public static StackRefusal Over( string category, int max, int used, int adding )
	{
		if ( max < 0 || adding <= 0 || used + adding <= max ) return null;

		return new StackRefusal
		{
			Reason = "stack.refuse.server_limit",
			Tokens = new Dictionary<string, string>
			{
				{ "category", category },
				{ "max", max.ToString() },
				{ "left", Math.Max( 0, max - used ).ToString() }
			}
		};
	}

	/// <summary>
	/// How many objects of <paramref name="category"/> the player has, as Sandbox counts them.
	/// </summary>
	public static int Used( PlayerData data, string category )
	{
		if ( data is null || !data.SpawnCounts.TryGetValue( category, out var used ) ) return 0;
		return used;
	}

	static StackRefusal Row( PlayerData data, string category, int max, int adding )
		=> Over( category, max, data is null ? Math.Max( 0, max ) : Used( data, category ), adding );

	/// <summary>
	/// Whether copies of <paramref name="model"/> count as explosives (from the model's data, as Sandbox reads it).
	/// </summary>
	public static bool IsExplosive( Model model ) => model?.Data?.Explosive == true;

	/// <summary>
	/// Whether copies of <paramref name="model"/> count as ragdolls (more than one physics part).
	/// </summary>
	public static bool IsRagdoll( Model model ) => (model?.Physics?.Parts?.Count ?? 0) > 1;
}
