/// <summary>
/// Draws one Circuit wire as a line between the two components it joins. Lives on the
/// target-side link object of the wire, so it goes away with the wire and travels in dupes.
/// </summary>
[Hide]
public sealed class CircuitWireBeam : Component
{
	/// <summary>
	/// The object of the component driving the wire.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost )]
	public GameObject From { get; set; }

	/// <summary>
	/// The object of the component the wire feeds.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost )]
	public GameObject To { get; set; }

	protected override void OnUpdate()
	{
		if ( !From.IsValid() || !To.IsValid() ) return;

		DebugOverlay.Line( From.WorldPosition, To.WorldPosition, CircuitLook.Accent );
	}
}
