//
// Client: draws the wire tool's port markers for the one part under the crosshair.
//

/// <summary>
/// Draws the wire tool's port markers in the world, from the list
/// <see cref="CircuitPortPick"/> laid out for the aimed part. The debug overlay is what Circuit
/// already draws with in a real game — wire lines, screen text and pixels — so it is the one
/// world drawing that reliably works: it needs no scene objects, no panels and no addon assets
/// (the harness mounts none), and its text billboards at a world point, which is what a marker
/// that always faces the player needs. Cost: one marker per port of the ONE part under the
/// crosshair, plus the pending wire's line — nothing for parts nobody aims at, and nothing at all
/// past <see cref="CircuitView.DrawDistance"/> of the camera.
/// </summary>
public static class CircuitPortMarkers
{
	/// <summary>
	/// The colour a marker glows while it would complete the wire being made.
	/// </summary>
	public static readonly Color Glow = "#7ce38b";

	/// <summary>
	/// The tint of a marker that wouldn't complete it.
	/// </summary>
	public static readonly Color Dimmed = Color.White.WithAlpha( 0.22f );

	/// <summary>
	/// The dot under a marker that already has wires.
	/// </summary>
	public static readonly Color WiredDot = "#3fa9f5";

	/// <summary>
	/// Draws one marker per port: its id in its kind's signal colour (a coloured dot instead when
	/// <paramref name="names"/> is off), a dot underneath when the port already has wires, the
	/// marker under the crosshair a little larger. Colours arrive on the markers themselves, set
	/// by the tool each frame (the accent for the port a wire starts on, <see cref="Glow"/> for
	/// ports that would take the other end, <see cref="Dimmed"/> for the rest).
	/// </summary>
	public static void Draw( IReadOnlyList<CircuitPortMarker> markers, bool names, string hoveredPortId, Vector3 partPosition )
	{
		if ( !CircuitView.Near( partPosition ) ) return;

		for ( var i = 0; i < markers.Count; i++ )
		{
			var marker = markers[i];
			var hovered = string.Equals( marker.Port.Id, hoveredPortId, StringComparison.OrdinalIgnoreCase );

			if ( names )
			{
				DebugOverlay.Text( marker.Position, marker.Port.Id, CircuitPortPick.TextSize + (hovered ? 4f : 0f), TextFlag.Center, marker.Colour, 0, false );
			}
			else
			{
				DebugOverlay.Sphere( new Sphere( marker.Position, hovered ? 3.2f : 2.4f ), marker.Colour );
			}

			if ( marker.Wired ) DebugOverlay.Sphere( new Sphere( marker.Position + Vector3.Down * 8f, 1.8f ), WiredDot );
		}
	}
}
