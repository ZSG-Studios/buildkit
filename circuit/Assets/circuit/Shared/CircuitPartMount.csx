/// <summary>
/// The weld that holds a placed part to the prop it was put on. A frozen or static support would
/// pin the part, so picking it up with the physgun lets go of that weld. Letting go again without
/// having moved it puts the weld back. A support that can move keeps the weld and comes along.
/// Door lock hardware always stays where it is.
/// </summary>
public static class CircuitPartMount
{
	// Closer than this to where it was picked up counts as a click, not a move.
	const float MovedDistance = 4;

	/// <summary>A released weld, kept while the part is held.</summary>
	public sealed class Lifted
	{
		public GameObject Support;
		public Transform SupportFrame;
		public Transform Pose;
	}

	/// <summary>Releases the weld if its support can't move; null when there was nothing to release.</summary>
	public static Lifted Release( CircuitComponent part )
	{
		if ( !part.IsValid() || part is CircuitDoorDevice || part is CircuitFadingDoor ) return null;

		var joint = part.GameObject.Components.Get<FixedJoint>( FindMode.EverythingInSelf );
		if ( joint is null || !joint.Body.IsValid() ) return null;

		var support = joint.Body.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors );
		if ( support.IsValid() && support.MotionEnabled ) return null;

		var lifted = new Lifted { Support = joint.Body, SupportFrame = joint.LocalFrame2, Pose = part.WorldTransform };
		joint.Destroy();
		part.GameObject.Network.Refresh();
		return lifted;
	}

	/// <summary>Welds an unmoved part back where it was.</summary>
	public static void Restore( CircuitComponent part, Lifted lifted )
	{
		if ( lifted is null || !part.IsValid() || part.GameObject.IsDestroyed || !lifted.Support.IsValid() ) return;
		if ( part.WorldPosition.Distance( lifted.Pose.Position ) > MovedDistance ) return;

		part.WorldTransform = lifted.Pose;
		if ( part.GameObject.Components.Get<Rigidbody>( FindMode.EverythingInSelf ) is { } body )
		{
			body.Velocity = Vector3.Zero;
			body.AngularVelocity = Vector3.Zero;
		}

		var joint = part.GameObject.AddComponent<FixedJoint>();
		joint.Attachment = Joint.AttachmentMode.LocalFrames;
		joint.LocalFrame1 = new Transform();
		joint.LocalFrame2 = lifted.SupportFrame;
		joint.AngularFrequency = 0;
		joint.LinearFrequency = 0;
		joint.Body = lifted.Support;
		joint.EnableCollision = false;
		part.GameObject.Network.Refresh();
	}
}
