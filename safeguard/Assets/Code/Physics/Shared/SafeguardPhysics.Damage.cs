namespace Buildkit.Safeguard;

// Anti prop-kill. Sandbox's Player.OnDamage raises IDamageable.IEvents.OnDamaging on the host before health changes;
// cancelling it here stops the damage, the knockback and the kill credit together.
public sealed partial class SafeguardPhysics : Component.IDamageable.IEvents
{
	private readonly Dictionary<string, RealTimeSince> logged = new();

	void Component.IDamageable.IEvents.OnDamaging( Component.IDamageable.DamageEvent e )
	{
		if ( e is null || e.Cancelled || !Networking.IsHost ) return;
		var current = rules;
		if ( !e.Victim.IsValid() ) return;

		// A city fixture (business NPC, counter, shelf) takes no damage of any kind: it cannot be killed.
		if ( current.FixturesOn && e.Victim.Root.Tags.Has( FixtureTag ) && e.Victim.Components.Get<Player>() is null )
		{
			e.Cancelled = true;
			e.AcceptedDamage = 0;
			if ( e.DamageInfo is { Damage: >= 1f } hit && RateLimit( $"fixture:{e.Victim.Root.Id}", 5f ) )
				Log.Info( $"[safeguard.physics] blocked {hit.Damage:0} damage to city fixture {e.Victim.Root.Name}"
					+ $" from {(hit.Attacker.IsValid() ? hit.Attacker.Root.Name : "unknown")}" );
			return;
		}

		if ( !(current.DamageOn || current.PickupsOn) || e.Victim.Components.Get<Player>() is not { } victim ) return;

		var reason = BlockReason( e.DamageInfo, victim, current );
		if ( reason is null ) return;

		e.Cancelled = true;
		e.AcceptedDamage = 0;
		if ( e.DamageInfo.Damage >= 1f ) LogBlocked( e.DamageInfo, victim, reason );
	}

	/// <summary>Why this damage to a player is blocked, or null to let it through. Host, pure decision.</summary>
	internal static string BlockReason( DamageInfo damage, Player victim, SafeguardPhysicsRules current )
	{
		if ( damage is null ) return null;
		var tags = damage.Tags;
		var attacker = damage.Attacker.IsValid() ? damage.Attacker.Root : null;
		var weapon = damage.Weapon.IsValid() ? damage.Weapon.Root : null;
		var self = victim.GameObject.Root;

		// A protected pickup (dropped cash) never hurts anyone, whatever the other switches say.
		if ( current.PickupsOn && (IsPickupRoot( attacker ) || IsPickupRoot( weapon )) ) return "pickup";

		var impact = tags.Contains( DamageTags.Impact );
		var crush = tags.Contains( DamageTags.Crush );
		var fall = tags.Contains( DamageTags.Fall );

		if ( current.BlockPropDamage && (impact || crush || fall) )
		{
			// The driver's own crash damage (crush, weapon = the vehicle) and a driven vehicle running someone over.
			if ( current.AllowVehicleDamage && crush && IsVehicle( weapon ) ) return null;
			if ( current.AllowVehicleDamage && impact && attacker is not null && DrivenVehicle( attacker ) ) return null;

			if ( impact && IsPhysicsObject( attacker, self ) ) return "prop impact";
			if ( crush && (IsPhysicsObject( attacker, self ) || IsPhysicsObject( weapon, self )) ) return "prop crush";
			// Landing after a prop launched you: Sandbox names the flinging object as the weapon.
			if ( fall && weapon is not null && weapon != self && IsPhysicsObject( weapon, self ) ) return "flung by a prop";
		}

		if ( current.BlockSpawnedDamage )
		{
			if ( current.AllowVehicleDamage && (IsVehicle( attacker ) || IsVehicle( weapon )) ) return null;
			if ( IsPlayerMade( attacker, self ) || IsPlayerMade( weapon, self ) )
				return tags.Contains( DamageTags.Explosion ) ? "player-made explosive" : "player-made object";
		}
		return null;
	}

	private static bool IsPickupRoot( GameObject root ) => root is not null && root.Tags.Has( PickupTag );

	private static bool IsPhysicsObject( GameObject root, GameObject self ) =>
		root is not null && root != self && !IsPlayerRoot( root ) && !IsVehicleDriven( root ) &&
		root.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndDescendants ) is not null;

	private static bool IsVehicleDriven( GameObject root ) => DrivenVehicle( root );

	private static bool IsPlayerMade( GameObject root, GameObject self ) =>
		root is not null && root != self && !IsPlayerRoot( root ) && !IsWeapon( root ) &&
		root.Components.Get<Ownable>() is not null && !IsCityRoot( root );

	/// <summary>Sandbox marks weapons as owned too; a weapon's damage is combat, not a prop.</summary>
	internal static bool IsWeapon( GameObject root ) =>
		root.Components.Get<BaseCombatWeapon>( FindMode.EverythingInSelfAndDescendants ) is not null;

	private static bool IsVehicle( GameObject root ) =>
		root is not null && root.Components.Get<FourWheelVehicle>( FindMode.EverythingInSelfAndDescendants ) is not null;

	private void LogBlocked( DamageInfo damage, Player victim, string reason )
	{
		var thrower = DamageBlame.Find( damage, victim.GameObject );
		var source = damage.Weapon.IsValid() ? damage.Weapon.Root : damage.Attacker.IsValid() ? damage.Attacker.Root : null;
		var owner = source?.Components.Get<Ownable>()?.Owner;
		var key = $"dmg:{(thrower?.Network.Owner ?? owner)?.Id ?? Guid.Empty}";
		if ( !RateLimit( key, 2f ) ) return;
		Log.Info( $"[safeguard.physics] blocked {reason} ({damage.Damage:0} damage) to {Name( victim.Network.Owner )}"
			+ $" from {source?.Name ?? "unknown"} owned by {Name( owner )}, handled by {Name( thrower?.Network.Owner )}" );
	}

	private bool RateLimit( string key, float seconds )
	{
		if ( logged.TryGetValue( key, out var since ) && since < seconds ) return false;
		logged[key] = 0;
		if ( logged.Count > 512 ) logged.Clear();
		return true;
	}

	private static string Name( Connection connection ) =>
		connection is null ? "nobody" : $"{connection.DisplayName} ({connection.SteamId})";
}
