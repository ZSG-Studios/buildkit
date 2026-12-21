public sealed class CircuitBend
{
	[Property] public GameObject Anchor { get; set; }
	[Property] public Vector3 Offset { get; set; }
	[Property] public bool Fixed { get; set; }

	public Vector3 Resolve( Vector3 previous ) => Fixed ? Offset :
		Anchor.IsValid() && !Anchor.IsDestroyed ? Anchor.WorldTransform.PointToWorld( Offset ) : previous;
}
