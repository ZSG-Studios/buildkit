/// <summary>Host scene limits. Zero disables optional caps.</summary>
public sealed class SafeguardPhysicsRules
{
	public bool Enabled { get; set; } = true;

	// Anti prop-kill
	/// <summary>Impact and crush damage from physics objects (thrown, flung, falling, pushed) never hurts players.</summary>
	public bool BlockPropDamage { get; set; } = true;
	/// <summary>Any other damage whose source is a player-made object (explosive props, spawned entities) never hurts players.</summary>
	public bool BlockSpawnedDamage { get; set; } = true;
	/// <summary>A vehicle with a driver still hurts players it hits, and its driver still takes crash damage.</summary>
	public bool AllowVehicleDamage { get; set; } = true;
	/// <summary>Cap the speed of props a player lets go of, throws or punts.</summary>
	public bool ThrowLimit { get; set; } = true;
	/// <summary>Highest speed (units per second) of a prop shortly after a player handled it.</summary>
	public int MaxThrowSpeed { get; set; } = 500;
	/// <summary>A released prop faster than this is frozen instead of slowed. 0 never freezes.</summary>
	public int FreezeThrowAbove { get; set; } = 2500;

	// Ghosting
	/// <summary>Spawn and hold ghosting. Off leaves push, surf and climb ghosting to their own switches.</summary>
	public bool Ghosting { get; set; } = true;
	/// <summary>A new or pasted prop that overlaps a player is ghosted until nobody is inside it.</summary>
	public bool GhostOnSpawn { get; set; } = true;
	/// <summary>A prop held with the physgun or by hand is ghosted while a player is near it.</summary>
	public bool GhostHeld { get; set; } = true;
	/// <summary>How near (units) a player must be for a held prop to ghost. 0 ghosts every held prop.</summary>
	public int GhostHeldRadius { get; set; } = 250;

	// Push, surf, climb
	/// <summary>A moving prop touching a player is ghosted so it cannot push them.</summary>
	public bool AntiPush { get; set; } = true;
	/// <summary>Speed (units per second) above which a touching prop counts as pushing.</summary>
	public int PushSpeed { get; set; } = 40;
	/// <summary>A moving prop someone stands on is ghosted so nobody can ride or surf it.</summary>
	public bool AntiSurf { get; set; } = true;
	/// <summary>Speed (units per second) above which a prop under a player counts as surfing.</summary>
	public int SurfSpeed { get; set; } = 60;
	/// <summary>A held prop someone stands on is ghosted, so nobody climbs or lifts players with props.</summary>
	public bool AntiClimb { get; set; } = true;

	// City fixtures (business NPCs, store counters, shelves: roots tagged safeguard_fixture)
	/// <summary>Fixtures take no damage, cannot be grabbed with the physgun, and props pushing into them are ghosted.</summary>
	public bool ProtectFixtures { get; set; } = true;

	// Physics guards
	/// <summary>Unfrozen limits, lag guard and collision spam guard.</summary>
	public bool Guards { get; set; } = true;
	/// <summary>Unfrozen player-made props one player may have; the newest beyond it are frozen. 0 = no limit.</summary>
	public int MaxUnfrozenPerPlayer { get; set; } = 40;
	/// <summary>Unfrozen player-made props on the server; the newest beyond it are frozen. 0 = no limit.</summary>
	public int MaxUnfrozenTotal { get; set; } = 300;
	/// <summary>A host frame longer than this (milliseconds) counts as a lag frame. 0 turns the lag guard off.</summary>
	public int LagFrameMs { get; set; } = 150;
	/// <summary>Consecutive lag frames before the lag guard acts.</summary>
	public int LagFrames { get; set; } = 5;
	/// <summary>What the lag guard does.</summary>
	public SafeguardLagAction LagAction { get; set; } = SafeguardLagAction.Freeze;
	/// <summary>Count each tracked prop's own collisions for the spam guard. Off by default. A host that feeds
	/// RecordCollision is checked either way.</summary>
	public bool CollisionSpam { get; set; }
	/// <summary>Collisions per second that mark one prop as spam; it is frozen. 0 turns the check off.</summary>
	public int CollisionSpamPerSecond { get; set; } = 80;

	// World pickups (dropped cash and other registered pickup objects)
	/// <summary>Registered pickups are non-solid to players, harmless, speed-capped, merged, capped per area and despawned.</summary>
	public bool Pickups { get; set; } = true;
	/// <summary>Seconds a pickup lies in the world before it is removed. 0 never removes it for age.</summary>
	public int PickupLifetime { get; set; } = 300;
	/// <summary>Pickups of the same kind that come to rest this close (units) merge into the older one. 0 never merges.</summary>
	public int PickupMergeRadius { get; set; } = 64;
	/// <summary>The radius (units) of the area <see cref="PickupsPerArea"/> counts in. 0 turns the area cap off.</summary>
	public int PickupAreaRadius { get; set; } = 512;
	/// <summary>Most pickups in one area; beyond it the newest merge into older ones, else the oldest go. 0 = no limit.</summary>
	public int PickupsPerArea { get; set; } = 10;
	/// <summary>Most pickups on the server; beyond it the oldest go. 0 = no limit.</summary>
	public int MaxPickupsTotal { get; set; } = 200;
	/// <summary>Highest speed (units per second) of a pickup. 0 = no limit.</summary>
	public int PickupMaxSpeed { get; set; } = 400;

	public bool PickupsOn => Enabled && Pickups;
	public bool DamageOn => Enabled && (BlockPropDamage || BlockSpawnedDamage);
	public bool ThrowOn => Enabled && ThrowLimit;
	public bool GuardsOn => Enabled && Guards;
	public bool FixturesOn => Enabled && ProtectFixtures;
}
