/// <summary>
/// Sandbox's own per-player limits (props, explosives, ragdolls, constraints), checked for a whole
/// stack before it is queued. Sandbox checks a tool action against them before it runs, but only for
/// the tools it knows, and a stack places many objects from one action, so without this a player near
/// a limit could pass it by a whole stack. The rules mirror Sandbox's LimitsSystem: they apply only in
/// multiplayer, never to the host, a limit below zero is off, and the counts are the player's
/// <see cref="PlayerData.SpawnCounts"/>, which Sandbox updates when the stack's post tool action fires.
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
	/// Counts <paramref name="copies"/> toward <paramref name="owner"/>'s Sandbox limits directly, for a
	/// stack whose tool went away before it could fire its post tool action (which is how Sandbox
	/// normally hears about them). Sandbox ignores this outside multiplayer, as it does for every count.
	/// </summary>
	public static void Count( Connection owner, List<GameObject> copies )
	{
		if ( owner is null || copies is null || copies.Count == 0 ) return;

		var counter = StackServerHost.State().CountOrphans;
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
		=> Applies( caller ) ? Fits( PlayerData.For( caller ), source, request ) : null;

	/// <summary>
	/// The check itself, against one player's counts (none: no room, as Sandbox treats a player it has
	/// no data for) and Sandbox's current maximums.
	/// </summary>
	public static StackRefusal Fits( PlayerData data, GameObject source, StackRequest request )
	{
		var model = source.GetComponent<Prop>()?.Model;
		var count = request.Count;

		return Row( data, Props, LimitsSystem.MaxPropsPerPlayer, count )
			?? Row( data, Explosives, LimitsSystem.MaxExplosivesPerPlayer, IsExplosive( model ) ? count : 0 )
			?? Row( data, Ragdolls, LimitsSystem.MaxRagdolls, IsRagdoll( model ) ? count : 0 )
			?? Row( data, Constraints, LimitsSystem.MaxConstraints, count * ConstraintsPerCopy( request ) );
	}

	/// <summary>
	/// How many constraint objects each copy brings: one for a weld, one for a no-collide.
	/// </summary>
	public static int ConstraintsPerCopy( StackRequest request )
		=> (request.Weld == StackWeld.None ? 0 : 1) + (request.NoCollide ? 1 : 0);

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
