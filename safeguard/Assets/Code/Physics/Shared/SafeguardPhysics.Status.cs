namespace Buildkit.Safeguard;

// Host console status, also in the editor: what is on and what each tracked prop is doing right now.
public sealed partial class SafeguardPhysics
{
	/// <summary>Where the active rules came from, for the status line.</summary>
	internal static string RulesSource { get; set; } = "defaults";

	[ConCmd( "safeguard_physics_status", ConVarFlags.Server | ConVarFlags.Admin, Help = "Prop safety: active rules and the state of player-made props (ghosted, held, unfrozen)." )]
	internal static void StatusCommand( string detail = "" )
	{
		if ( !Networking.IsHost || Current is not { } system ) return;
		var r = rules;
		Log.Info( $"[safeguard.physics] rules from {RulesSource}: Enabled={r.Enabled} BlockPropDamage={r.BlockPropDamage} BlockSpawnedDamage={r.BlockSpawnedDamage} AllowVehicleDamage={r.AllowVehicleDamage}"
			+ $" ThrowLimit={r.ThrowLimit} ({r.MaxThrowSpeed}, freeze above {r.FreezeThrowAbove}) Ghosting={r.Ghosting} (spawn {r.GhostOnSpawn}, held {r.GhostHeld} r{r.GhostHeldRadius})"
			+ $" AntiPush={r.AntiPush} ({r.PushSpeed}) AntiSurf={r.AntiSurf} ({r.SurfSpeed}) AntiClimb={r.AntiClimb} ProtectFixtures={r.ProtectFixtures}"
			+ $" Guards={r.Guards} (per player {r.MaxUnfrozenPerPlayer}, total {r.MaxUnfrozenTotal}, lag {r.LagFrameMs} ms x{r.LagFrames} {r.LagAction}, spam {r.CollisionSpamPerSecond}/s)"
			+ $" Pickups={r.Pickups} (life {r.PickupLifetime} s, merge {r.PickupMergeRadius}, {r.PickupsPerArea} per {r.PickupAreaRadius}, total {r.MaxPickupsTotal}, speed {r.PickupMaxSpeed})" );

		var props = system.Scene.GetAllComponents<SafeguardProp>().Where( x => x.IsValid() ).ToList();
		var ghosted = props.Count( x => x.Ghosted );
		var held = props.Count( x => x.Held );
		var moving = props.Count( x => Unfrozen( x.GameObject ) );
		var rule = system.Scene.PhysicsWorld?.GetCollisionRule( Tags.Player, GhostTag );
		Log.Info( $"[safeguard.physics] {props.Count} player-made props: {ghosted} ghosted, {held} held, {moving} unfrozen. Ghost rule {Tags.Player} x {GhostTag} = {rule}" );
		var pickupRule = system.Scene.PhysicsWorld?.GetCollisionRule( Tags.Player, PickupTag );
		Log.Info( $"[safeguard.physics] {system.pickups.Count( Alive )} pickups. Pickup rule {Tags.Player} x {PickupTag} = {pickupRule}" );
		var fixtureRule = system.Scene.PhysicsWorld?.GetCollisionRule( FixtureTag, GhostTag );
		Log.Info( $"[safeguard.physics] {system.fixtures.Count( x => x.IsValid() )} city fixtures ({FixtureTag}). Rule {FixtureTag} x {GhostTag} = {fixtureRule}; {system.vehicleGhosts.Count} vehicles passing through fixtures, rule {FixtureTag} x {VehicleGhostTag} = {system.Scene.PhysicsWorld?.GetCollisionRule( FixtureTag, VehicleGhostTag )}" );
		if ( detail != "props" ) return;
		foreach ( var safety in props.OrderByDescending( x => x.Order ).Take( 40 ) )
		{
			var root = safety.GameObject;
			Log.Info( $"[safeguard.physics]   #{safety.Order} {root.Name} owner {Name( root.Components.Get<Ownable>()?.Owner )}"
				+ $" ghosted={safety.Ghosted}{(safety.Ghosted ? $" ({safety.GhostReason ?? "copied"})" : "")} held={safety.Held} unfrozen={Unfrozen( root )} speed={Speed( root ):0}" );
		}
	}
}
