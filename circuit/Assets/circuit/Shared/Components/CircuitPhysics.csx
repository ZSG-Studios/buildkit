/// <summary>
/// What physics components share: the object a component is welded to, the body it pushes,
/// the beam it traces out of its face, and pushing with the policy's cap. Host side.
/// </summary>
public static class CircuitPhysics
{
	/// <summary>
	/// The object <paramref name="component"/>'s weld (its FixedJoint) holds it to, or null.
	/// </summary>
	public static GameObject Welded( Component component )
	{
		if ( !component.IsValid() ) return null;

		var joint = component.GameObject.Components.Get<FixedJoint>( FindMode.EverythingInSelf );
		return joint is not null && joint.Body.IsValid() ? joint.Body : null;
	}

	/// <summary>
	/// The body a component pushes: the prop it's welded to, else its own.
	/// </summary>
	public static Rigidbody Body( Component component )
	{
		if ( !component.IsValid() ) return null;

		var welded = Welded( component );
		var body = welded.IsValid() ? welded.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors ) : null;
		return body ?? component.GameObject.Components.Get<Rigidbody>( FindMode.EverythingInSelf );
	}

	/// <summary>
	/// Traces <paramref name="length"/> units straight out of <paramref name="component"/>'s face
	/// (its forward), ignoring the component itself.
	/// </summary>
	public static SceneTraceResult Beam( Component component, float length )
	{
		var start = component.WorldPosition;
		var end = start + component.WorldRotation.Forward * length;
		return component.Scene.Trace.Ray( start, end ).IgnoreGameObjectHierarchy( component.GameObject ).Run();
	}

	/// <summary>
	/// <paramref name="acceleration"/> with its length capped at the policy's MaxAcceleration
	/// (zero when it isn't a real vector).
	/// </summary>
	public static Vector3 Cap( Vector3 acceleration )
	{
		if ( !CircuitPlacement.IsFinite( acceleration ) ) return Vector3.Zero;

		var max = CircuitHost.Limits().MaxAcceleration;
		return acceleration.Length > max ? acceleration.Normal * max : acceleration;
	}

	/// <summary>
	/// A length clamped to 0…the policy's MaxRange (0 when it isn't a real number).
	/// </summary>
	public static float Range( float length ) => float.IsFinite( length ) ? Math.Clamp( length, 0, CircuitHost.Limits().MaxRange ) : 0;

	/// <summary>
	/// Pushes <paramref name="body"/> with <paramref name="acceleration"/> (capped) for this tick, as
	/// a force of acceleration × mass. Returns the force applied.
	/// </summary>
	public static Vector3 Push( Rigidbody body, Vector3 acceleration )
	{
		if ( !body.IsValid() ) return Vector3.Zero;

		var force = Cap( acceleration ) * body.Mass;
		if ( force.IsNearZeroLength ) return Vector3.Zero;

		body.ApplyForce( force );
		return force;
	}
	/// <summary>
	/// Joins <paramref name="anchor"/> to <paramref name="target"/> with a weld (else a no-collide)
	/// held by a new child of the anchor, which isn't saved or networked: whoever made it rebuilds
	/// it. Returns that child; destroy it to undo the join. Host only.
	/// </summary>
	public static GameObject Join( GameObject anchor, GameObject target, bool weld )
	{
		var go = new GameObject( anchor, true, weld ? "circuit_weld" : "circuit_nocollide" );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		go.Tags.Add( "constraint" );

		if ( weld )
		{
			var joint = go.AddComponent<FixedJoint>();
			joint.Attachment = Joint.AttachmentMode.Auto;
			joint.Body = target;
			joint.EnableCollision = false;
			joint.AngularFrequency = 0;
			joint.LinearFrequency = 0;
		}
		else
		{
			go.AddComponent<PhysicsFilter>().Body = target;
		}

		return go;
	}

	/// <summary>
	/// Destroys a join made by <see cref="Join"/>, if it's still there. Returns null, for clearing the field holding it.
	/// </summary>
	public static GameObject Drop( GameObject join )
	{
		if ( join.IsValid() ) join.Destroy();
		return null;
	}

	/// <summary>
	/// Whether <paramref name="component"/> may act on <paramref name="target"/> (weld, no-collide,
	/// push or plug into it): it belongs to nobody and isn't a player, or the component's owner has
	/// access to it. So a latch can't grab, a forcer can't push and a socket can't take another
	/// player's props, or another player.
	/// </summary>
	public static bool MayTouch( CircuitComponent component, GameObject target )
	{
		if ( !component.IsValid() || !target.IsValid() ) return false;

		var ownable = target.Components.Get<Ownable>( FindMode.EverythingInSelfAndAncestors );
		var player = OwnableExtensions.FindPlayer( target );
		return (!ownable.IsValid() && player is null) || OwnableExtensions.HasAccess( target, component.Owner );
	}

	/// <summary>
	/// The player a filter is asked about for <paramref name="target"/>: itself when it is a player,
	/// else its owner's player; null when it belongs to nobody, which no filter lets through.
	/// </summary>
	public static GameObject Whose( GameObject target )
	{
		if ( !target.IsValid() ) return null;

		var player = OwnableExtensions.FindPlayer( target );
		if ( player is not null ) return player.GameObject;

		var owner = target.Components.Get<Ownable>( FindMode.EverythingInSelfAndAncestors )?.Owner;
		return owner is null ? null : Player.FindForConnection( owner )?.GameObject;
	}

	/// <summary>
	/// Whether <paramref name="component"/> may weld or no-collide <paramref name="target"/> (see <see cref="MayTouch"/>).
	/// </summary>
	public static bool MayJoin( CircuitComponent component, GameObject target ) => MayTouch( component, target );
}

/// <summary>
/// A part's On button: held, or in toggle mode flipped by each new press. Not saved, so a loaded or
/// copied toggle starts off.
/// </summary>
public sealed class CircuitSwitch
{
	bool held;
	bool latched;

	/// <summary>Takes the On input's level now and says whether the part is on.</summary>
	public bool Read( bool input, bool toggle )
	{
		// Held, the latch follows the button, so turning Toggle on keeps what the part was doing.
		if ( !toggle ) latched = input;
		else if ( input && !held ) latched = !latched;
		held = input;
		return latched;
	}
}
