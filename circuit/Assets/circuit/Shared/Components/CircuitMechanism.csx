/// <summary>Shared selection rules for the linking tool and the host.</summary>
public static class CircuitMechanism
{
	public const int Limit = 16;

	public static bool Allowed( CircuitComponent controller, GameObject end )
	{
		if ( !end.IsValid() || end.Scene != controller.Scene || end.Tags.Has( "player" ) || end.Root.Tags.Has( "player" )
			|| OwnableExtensions.FindPlayer( end ) is not null ) return false;
		var owner = controller.Owner;
		if ( owner is null && controller.GameObject.Components.Get<Ownable>( FindMode.EverythingInSelfAndAncestors ).IsValid() ) return false;
		if ( owner is not null && !Connection.All.Any( c => c.Id == owner.Id ) ) return false;
		return CircuitPhysics.MayTouch( controller, end );
	}

	public static Component Pick( CircuitComponent controller, GameObject root, Vector3 at )
	{
		if ( !controller.IsValid() || !root.IsValid() || controller.Scene != root.Scene || !CircuitPlacement.IsFinite( at ) ) return null;
		if ( controller is CircuitServo servo )
			return root.Components.GetAll<HingeJoint>( FindMode.EverythingInSelfAndDescendants )
				.Where( x => servo.Eligible( x ) ).OrderBy( x => x.WorldPosition.Distance( at ) ).FirstOrDefault();
		if ( controller is CircuitHydraulicController hydraulic )
			return root.Components.GetAll<LengthConstraintEntity>( FindMode.EverythingInSelfAndDescendants )
				.Where( x => hydraulic.Eligible( x ) ).OrderBy( x => x.WorldPosition.Distance( at ) ).FirstOrDefault();
		return null;
	}

	// Resolve the current nearest eligible mechanism, never a fallback sibling.
	public static Component PickExpected( CircuitComponent controller, GameObject root, Vector3 at, Guid expected )
	{
		if ( expected == Guid.Empty || !controller.IsValid() || !controller.Active ||
			controller.GameObject.IsDestroyed || !root.IsValid() || root.IsDestroyed ) return null;
		var pick = Pick( controller, root, at );
		return pick.IsValid() && !pick.GameObject.IsDestroyed && pick.Id == expected ? pick : null;
	}

	public static void Refresh( CircuitComponent controller )
	{
		if ( Networking.IsHost && controller.GameObject.Network.Active ) controller.GameObject.Network.Refresh( controller );
	}
}
