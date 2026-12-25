/// <summary>Host damage cancellation for players, pickups and protected fixtures.</summary>
public static class SafeguardDamage
{
	public static void Apply( Component.IDamageable.DamageEvent e, SafeguardPhysicsRules current )
	{
		if ( e is null || e.Cancelled || !Networking.IsHost ) return;
		if ( !e.Victim.IsValid() ) return;

		// A tagged NPC cannot be hurt. Sandbox raises this event only for players and NPCs, so tagged props still take damage.
		if ( current.FixturesOn && e.Victim.Root.Tags.Has( SafeguardPhysicsTags.FixtureTag() ) && e.Victim.Components.Get<Player>() is null )
		{
			e.Cancelled = true;
			e.AcceptedDamage = 0;
			return;
		}

		if ( !(current.DamageOn || current.PickupsOn) ) return;
		var victim = e.Victim.Components.Get<Player>();
		if ( !victim.IsValid() ) return;

		var reason = BlockReason( e.DamageInfo, victim, current );
		if ( reason is null ) return;

		e.Cancelled = true;
		e.AcceptedDamage = 0;
	}

	/// <summary>Why this damage to a player is blocked, or null to let it through. Host, pure decision.</summary>
	public static string BlockReason( DamageInfo damage, Player victim, SafeguardPhysicsRules current )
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
			if ( current.AllowVehicleDamage && crush && SafeguardBodies.IsVehicle( weapon ) ) return null;
			if ( current.AllowVehicleDamage && impact && attacker is not null && SafeguardBodies.DrivenVehicle( attacker ) ) return null;

			if ( impact && IsPhysicsObject( attacker, self ) ) return "prop impact";
			if ( crush && (IsPhysicsObject( attacker, self ) || IsPhysicsObject( weapon, self )) ) return "prop crush";
			// Landing after a prop launched you: Sandbox names the flinging object as the weapon.
			if ( fall && weapon is not null && weapon != self && IsPhysicsObject( weapon, self ) ) return "flung by a prop";
		}

		if ( current.BlockSpawnedDamage )
		{
			if ( current.AllowVehicleDamage && (SafeguardBodies.IsVehicle( attacker ) || SafeguardBodies.IsVehicle( weapon )) ) return null;
			if ( IsPlayerMade( attacker, self ) || IsPlayerMade( weapon, self ) )
				return tags.Contains( DamageTags.Explosion ) ? "player-made explosive" : "player-made object";
		}
		return null;
	}

	private static bool IsPickupRoot( GameObject root ) => root is not null && root.Tags.Has( SafeguardPhysicsTags.PickupTag() );

	private static bool IsPhysicsObject( GameObject root, GameObject self ) =>
		root is not null && root != self && !SafeguardPhysicsTags.IsPlayer( root ) && !SafeguardBodies.DrivenVehicle( root ) &&
		root.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndDescendants ) is not null;

	private static bool IsPlayerMade( GameObject root, GameObject self ) =>
		root is not null && root != self && !SafeguardPhysicsTags.IsPlayer( root ) && !SafeguardBodies.IsWeapon( root ) &&
		root.GetComponent<Ownable>( true ) is not null && !SafeguardBodies.IsCityRoot( root );
}
