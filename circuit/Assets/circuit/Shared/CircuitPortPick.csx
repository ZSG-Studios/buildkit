//
// Pure port layout and picking for the wire tool: which marker is under the crosshair.
//

/// <summary>
/// One port marker on the aimed part: the port, its row and column (set once, when the part
/// changes) and its world position (recomputed while the part is aimed). The wire tool owns the
/// lists, so aiming never allocates; the client draw helper (<c>CircuitPortMarkers</c>) turns
/// these into world text.
/// </summary>
public sealed class CircuitPortMarker
{
	/// <summary>
	/// The port this marker stands for.
	/// </summary>
	public CircuitPort Port { get; set; }

	/// <summary>
	/// 0 for the outputs row (lower), 1 for the inputs row (upper).
	/// </summary>
	public int Row { get; set; }

	/// <summary>
	/// The port's place in its row (0 = the part's left, in declaration order).
	/// </summary>
	public int Column { get; set; }

	/// <summary>
	/// How many markers share this row (the row spreads around its middle).
	/// </summary>
	public int Spread { get; set; }

	/// <summary>
	/// The marker's world position (a row above the part's top face).
	/// </summary>
	public Vector3 Position { get; set; }

	/// <summary>
	/// Set each frame by the wire tool: whether a wire already touches this port (a small dot
	/// under the label shows it).
	/// </summary>
	public bool Wired { get; set; }

	/// <summary>
	/// Set each frame by the wire tool: the colour this marker draws in (its kind's signal
	/// colour, the accent while a wire starts here, green when it would complete a valid wire,
	/// dimmed when it wouldn't).
	/// </summary>
	public Color Colour { get; set; }
}

/// <summary>
/// Where the wire tool's port markers sit on the aimed part and which one the crosshair is over.
/// Pure Vector3/Rotation maths on <see cref="CircuitPort"/>s, so it runs — and is tested — on the
/// host: outputs occupy one row above the part, inputs another above it, both spread evenly along
/// the part's right axis; a pick is the marker nearest the aim ray within a tolerance that grows
/// with distance, so a marker stays easy to aim at from two to eight metres. Nothing here knows
/// about players, traces or drawing.
/// </summary>
public static class CircuitPortPick
{
	/// <summary>
	/// The first marker row's height above the part's top face.
	/// </summary>
	public const float RowLift = 9f;

	/// <summary>
	/// The gap between the outputs row (lower) and the inputs row (upper).
	/// </summary>
	public const float RowHeight = 13f;

	/// <summary>
	/// The space between neighbouring markers in a row.
	/// </summary>
	public const float Spacing = 15f;

	/// <summary>
	/// The marker label's world text size (the screens draw their text at 16 too).
	/// </summary>
	public const float TextSize = 16f;

	/// <summary>
	/// The smallest perpendicular distance from the aim ray that still picks a marker (close up).
	/// </summary>
	public const float MinTolerance = 2.5f;

	/// <summary>
	/// How fast the pick tolerance grows with distance (a twentieth of the way to the marker), so
	/// a marker a few metres away is still easy to aim at.
	/// </summary>
	public const float ToleranceSlope = 0.05f;

	/// <summary>
	/// Markers nearer the eye than this are never picked (you are inside the part).
	/// </summary>
	public const float MinPickDistance = 20f;

	/// <summary>
	/// The signal colour of a port kind: markers draw their labels in it, so a port's kind reads
	/// without reading.
	/// </summary>
	public static Color SignalColour( CircuitType type )
	{
		switch ( type )
		{
			case CircuitType.Number: return "#6fc3ff";
			case CircuitType.Bool: return "#7de38a";
			case CircuitType.String: return "#ffd866";
			case CircuitType.Vector: return "#e38adf";
			case CircuitType.Angle: return "#66e3d5";
			case CircuitType.Entity: return "#ff8a7a";
			case CircuitType.Array: return "#c8ccd4";
			default: return "#9aa3ad";
		}
	}

	/// <summary>
	/// Fills <paramref name="into"/> (cleared first) with one marker per port of
	/// <paramref name="ports"/>: outputs in row 0, inputs in row 1, in declaration order. Called
	/// again only when the part changes; <see cref="Place"/> keeps the positions fresh.
	/// </summary>
	public static void Build( CircuitPorts ports, List<CircuitPortMarker> into )
	{
		into.Clear();
		if ( ports is null ) return;

		AddRow( into, 0, ports.Outputs );
		AddRow( into, 1, ports.Inputs );
	}

	static void AddRow( List<CircuitPortMarker> into, int row, IReadOnlyList<CircuitPort> ports )
	{
		for ( var i = 0; i < ports.Count; i++ )
		{
			into.Add( new CircuitPortMarker { Port = ports[i], Row = row, Column = i, Spread = ports.Count } );
		}
	}

	/// <summary>
	/// Recomputes every marker's world position for a part at <paramref name="center"/> turned
	/// <paramref name="rotation"/>: rows above the part's top face, spread along its right axis
	/// around the middle. Every marker must have come from <see cref="Build"/> for the same ports.
	/// </summary>
	public static void Place( IReadOnlyList<CircuitPortMarker> markers, Vector3 center, Rotation rotation, float halfExtent )
	{
		var up = rotation.Up;
		var right = rotation.Right;
		var top = center + up * (halfExtent + RowLift);

		for ( var i = 0; i < markers.Count; i++ )
		{
			var marker = markers[i];
			var row = top + up * (marker.Row * RowHeight);
			marker.Position = row + right * ((marker.Column - (marker.Spread - 1) * 0.5f) * Spacing);
		}
	}

	/// <summary>
	/// The marker under the aim ray: the one with the smallest perpendicular offset within a
	/// tolerance of <see cref="MinTolerance"/> plus <see cref="ToleranceSlope"/> of the distance
	/// to it, and never nearer than <see cref="MinPickDistance"/>. Null when the ray misses them
	/// all; the nearest wins when two overlap.
	/// </summary>
	public static CircuitPortMarker Pick( IReadOnlyList<CircuitPortMarker> markers, Ray aim )
	{
		CircuitPortMarker best = null;
		var bestOffset = 0f;

		for ( var i = 0; i < markers.Count; i++ )
		{
			var marker = markers[i];
			var to = marker.Position - aim.Position;
			var along = Vector3.Dot( to, aim.Forward );
			if ( along < MinPickDistance ) continue;

			var closest = aim.Position + aim.Forward * along;
			var offset = (marker.Position - closest).Length;
			if ( offset > MinTolerance + along * ToleranceSlope ) continue;

			if ( best is null || offset < bestOffset )
			{
				best = marker;
				bestOffset = offset;
			}
		}

		return best;
	}
}
