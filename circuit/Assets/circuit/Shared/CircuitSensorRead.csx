/// <summary>What the sensors read off players and objects.</summary>
public static class CircuitSensorRead
{
	/// <summary>Whether this part may learn where that player is, by every wire's rule (<see cref="CircuitSight"/>).
	/// Null when the part has no physics query left this tick.</summary>
	public static bool? Sees( CircuitComponent from, GameObject player )
	{
		var sees = CircuitSight.Sees( from, player );
		return sees < 0 ? null : sees == 1;
	}

	/// <summary>The middle of a standing player, whose own position is at the feet.</summary>
	public static Vector3 Middle( GameObject player ) => player.WorldPosition + Vector3.Up * 36;

	/// <summary>The player this object is, or belongs to.</summary>
	public static Player PlayerOf( GameObject target ) =>
		target.IsValid() && !target.IsDestroyed ? target.Components.Get<Player>( FindMode.EverythingInSelfAndAncestors ) : null;

	/// <summary>The health of a player, NPC or breakable prop, else 0.</summary>
	public static float Health( GameObject target )
	{
		if ( !target.IsValid() ) return 0;
		return target.Components.Get<Player>( FindMode.EverythingInSelfAndDescendants )?.Health
			?? target.Components.Get<BaseNpc>( FindMode.EverythingInSelfAndDescendants )?.Health
			?? target.Components.Get<Prop>( FindMode.EverythingInSelfAndDescendants )?.Health ?? 0;
	}
}
