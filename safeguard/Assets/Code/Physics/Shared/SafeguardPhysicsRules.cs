namespace Buildkit.Safeguard;

/// <summary>
/// Prop safety rules (anti prop-kill, ghosting, push/surf/climb, physics guards). Immutable; the host swaps the whole
/// object after a successful read of <c>safeguard/physics-safety.json</c>. Defaults are the shipped behaviour: everything on.
/// See Physics.md for each field.
/// </summary>
public sealed record SafeguardPhysicsRules
{
	/// <summary>The shipped defaults: every protection on.</summary>
	public static SafeguardPhysicsRules Defaults { get; } = new();

	/// <summary>Master switch. Off turns every part below off.</summary>
	public bool Enabled { get; init; } = true;

	// Anti prop-kill
	/// <summary>Impact and crush damage from physics objects (thrown, flung, falling, pushed) never hurts players.</summary>
	public bool BlockPropDamage { get; init; } = true;
	/// <summary>Any other damage whose source is a player-made object (explosive props, spawned entities) never hurts players.</summary>
	public bool BlockSpawnedDamage { get; init; } = true;
	/// <summary>A vehicle with a driver still hurts players it hits, and its driver still takes crash damage.</summary>
	public bool AllowVehicleDamage { get; init; } = true;
	/// <summary>Cap the speed of props a player lets go of, throws or punts.</summary>
	public bool ThrowLimit { get; init; } = true;
	/// <summary>Highest speed (units per second) of a prop shortly after a player handled it.</summary>
	public int MaxThrowSpeed { get; init; } = 500;
	/// <summary>A released prop faster than this is frozen instead of slowed. 0 never freezes.</summary>
	public int FreezeThrowAbove { get; init; } = 2500;

	// Ghosting
	/// <summary>Spawn and hold ghosting. Off leaves push, surf and climb ghosting to their own switches.</summary>
	public bool Ghosting { get; init; } = true;
	/// <summary>A new or pasted prop that overlaps a player is ghosted until nobody is inside it.</summary>
	public bool GhostOnSpawn { get; init; } = true;
	/// <summary>A prop held with the physgun or by hand is ghosted while a player is near it.</summary>
	public bool GhostHeld { get; init; } = true;
	/// <summary>How near (units) a player must be for a held prop to ghost. 0 ghosts every held prop.</summary>
	public int GhostHeldRadius { get; init; } = 250;

	// Push, surf, climb
	/// <summary>A moving prop touching a player is ghosted so it cannot push them.</summary>
	public bool AntiPush { get; init; } = true;
	/// <summary>Speed (units per second) above which a touching prop counts as pushing.</summary>
	public int PushSpeed { get; init; } = 40;
	/// <summary>A moving prop someone stands on is ghosted so nobody can ride or surf it.</summary>
	public bool AntiSurf { get; init; } = true;
	/// <summary>Speed (units per second) above which a prop under a player counts as surfing.</summary>
	public int SurfSpeed { get; init; } = 60;
	/// <summary>A held prop someone stands on is ghosted, so nobody climbs or lifts players with props.</summary>
	public bool AntiClimb { get; init; } = true;

	// City fixtures (business NPCs, store counters, shelves: roots tagged safeguard_fixture)
	/// <summary>Fixtures take no damage, cannot be grabbed with the physgun, and props pushing into them are ghosted.</summary>
	public bool ProtectFixtures { get; init; } = true;

	// Physics guards
	/// <summary>Unfrozen limits, lag guard and collision spam guard.</summary>
	public bool Guards { get; init; } = true;
	/// <summary>Unfrozen player-made props one player may have; the newest beyond it are frozen. 0 = no limit.</summary>
	public int MaxUnfrozenPerPlayer { get; init; } = 40;
	/// <summary>Unfrozen player-made props on the server; the newest beyond it are frozen. 0 = no limit.</summary>
	public int MaxUnfrozenTotal { get; init; } = 300;
	/// <summary>A host frame longer than this (milliseconds) counts as a lag frame. 0 turns the lag guard off.</summary>
	public int LagFrameMs { get; init; } = 150;
	/// <summary>Consecutive lag frames before the lag guard acts.</summary>
	public int LagFrames { get; init; } = 5;
	/// <summary>What the lag guard does.</summary>
	public SafeguardLagAction LagAction { get; init; } = SafeguardLagAction.Freeze;
	/// <summary>Collisions per second that mark one prop as spam; it is frozen. 0 turns the check off.</summary>
	public int CollisionSpamPerSecond { get; init; } = 80;

	// World pickups (dropped cash and other ISafeguardPickup objects)
	/// <summary>Registered pickups are non-solid to players, harmless, speed-capped, merged, capped per area and despawned.</summary>
	public bool Pickups { get; init; } = true;
	/// <summary>Seconds a pickup lies in the world before it is removed. 0 never removes it for age.</summary>
	public int PickupLifetime { get; init; } = 300;
	/// <summary>Pickups of the same kind that come to rest this close (units) merge into the older one. 0 never merges.</summary>
	public int PickupMergeRadius { get; init; } = 64;
	/// <summary>The radius (units) of the area <see cref="PickupsPerArea"/> counts in. 0 turns the area cap off.</summary>
	public int PickupAreaRadius { get; init; } = 512;
	/// <summary>Most pickups in one area; beyond it the newest merge into older ones, else the oldest go. 0 = no limit.</summary>
	public int PickupsPerArea { get; init; } = 10;
	/// <summary>Most pickups on the server; beyond it the oldest go. 0 = no limit.</summary>
	public int MaxPickupsTotal { get; init; } = 200;
	/// <summary>Highest speed (units per second) of a pickup. 0 = no limit.</summary>
	public int PickupMaxSpeed { get; init; } = 400;

	internal bool PickupsOn => Enabled && Pickups;
	internal bool DamageOn => Enabled && (BlockPropDamage || BlockSpawnedDamage);
	internal bool ThrowOn => Enabled && ThrowLimit;
	internal bool GuardsOn => Enabled && Guards;
	internal bool FixturesOn => Enabled && ProtectFixtures;
}
