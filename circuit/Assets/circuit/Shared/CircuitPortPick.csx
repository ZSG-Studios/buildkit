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
	/// <summary>The colour of each wire at this port when there is more than one, else null.</summary>
	public IReadOnlyList<Color> Inks { get; set; }

	/// <summary>
	/// The port this marker stands for.
	/// </summary>
	public CircuitPort Port { get; set; }

	/// <summary>Localized caption above the first card of a Motion Sensor group.</summary>
	public string Heading { get; set; }

	/// <summary>
	/// 0 for the outputs row (lower), 1 for the inputs row (upper).
	/// </summary>
	public int Row { get; set; }

	/// <summary>
	/// The port's place in its row in display order.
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
	public bool Multiple { get; private set; }

	// Keep the dot for shared ports, but offer a direct disconnect only for a single end.
	public void ReadEnds( List<CircuitWireEnd> ends )
	{
		Wired = false;
		Multiple = false;
		foreach ( var end in ends )
		{
			if ( end.Input != Port.IsInput || end.Port != Port.Id ) continue;
			if ( Wired ) { Multiple = true; return; }
			Wired = true;
		}
	}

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

	/// <summary>Only the Motion Sensor presents its cards in groups. Keep the original port objects for picking.</summary>
	public static void BuildCards( CircuitComponent part, List<CircuitPortMarker> into )
	{
		if ( part is not CircuitGps )
		{
			Build( part?.Ports, into );
			return;
		}

		into.Clear();
		AddRow( into, 0, CircuitMotionGroups.Ordered( part.Ports.Outputs ) );
		foreach ( var marker in into ) marker.Heading = CircuitMotionGroups.Heading( marker.Port.Id );
		AddRow( into, 1, part.Ports.Inputs );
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

/// <summary>
/// The free part of the view as slopes from the eye: how far right and up per unit forward.
/// </summary>
public sealed class CircuitCardArea
{
	public readonly float Left;
	public readonly float Right;
	public readonly float Bottom;
	public readonly float Top;

	/// <summary>Ports are picked with the crosshair, by turning the view, instead of with a cursor.</summary>
	public readonly bool Crosshair;

	public CircuitCardArea( float left, float right, float bottom, float top, bool crosshair = false )
	{
		Left = left;
		Right = right;
		Bottom = bottom;
		Top = top;
		Crosshair = crosshair;
	}

	public float Width => Right - Left;
	public float Height => Top - Bottom;

	/// <summary>The area a rectangle of screen pixels covers, or null when there is no room left.</summary>
	public static CircuitCardArea Of( CameraComponent view, Rect pixels, bool crosshair )
	{
		if ( pixels.Width < 32f || pixels.Height < 32f ) return null;
		var low = Slope( view, new Vector2( pixels.Left, pixels.Bottom ) );
		var high = Slope( view, new Vector2( pixels.Right, pixels.Top ) );
		return new CircuitCardArea( low.x, high.x, low.y, high.y, crosshair );
	}

	static Vector2 Slope( CameraComponent view, Vector2 pixel )
	{
		var way = view.ScreenPixelToRay( pixel ).Forward;
		var camera = view.WorldRotation;
		return new Vector2( Vector3.Dot( way, camera.Right ), Vector3.Dot( way, camera.Up ) ) / Vector3.Dot( way, camera.Forward );
	}
}

/// <summary>World geometry shared by the visible cards and the ray test.</summary>
public sealed class CircuitPortCardLayout
{
	public const int RowsPerColumn = 8;
	public const float CellWidth = 176f;
	public const float CellHeight = 40f;
	public Vector3 Centre;
	public Rotation View;
	public float Unit;
	public int Rows;
	public int Columns;
	public int InputColumns;
	public bool Motion;

	public int ColumnOf( CircuitPortMarker card ) =>
		(card.Port.IsInput ? 0 : InputColumns) + card.Column / (Motion ? 4 : wrap);

	int wrap = RowsPerColumn;
	int keptWrap;
	// The cards' centre measured from the body: how far up and how far right.
	float approach;
	float side;
	// How far the block was moved to fit the free area.
	Vector3 slide;

	/// <summary>Other devices in the view, which the next placement keeps the cards off where it can.</summary>
	public IReadOnlyList<CircuitCardArea> Avoid { get; set; }

	// Measure the rendered silhouette in camera space, including rotation and nonuniform scale.
	// Keep the card plane parallel to the screen so both edges project the same distance.
	public void PlaceProjected( IReadOnlyList<CircuitPortMarker> markers, BBox bounds, Transform model, Vector3 eye, Rotation camera, CircuitCardArea area = null )
	{
		var delta = model.PointToWorld( bounds.Center ) - eye;
		var depth = Vector3.Dot( delta, camera.Forward );
		var left = float.MaxValue;
		var right = float.MinValue;
		var top = float.MinValue;
		var nearest = depth;
		for ( int i = 0; i < 8; i++ )
		{
			var corner = new Vector3( (i & 1) == 0 ? bounds.Mins.x : bounds.Maxs.x,
				(i & 2) == 0 ? bounds.Mins.y : bounds.Maxs.y, (i & 4) == 0 ? bounds.Mins.z : bounds.Maxs.z );
			var offset = model.PointToWorld( corner ) - eye;
			var z = Vector3.Dot( offset, camera.Forward );
			if ( z < 0.1f )
			{
				// A box crossing the near plane has no finite projected width.
				if ( area is not null && depth > 0.1f )
				{
					left = right = Vector3.Dot( delta, camera.Right ) / depth;
					top = Vector3.Dot( delta, camera.Up ) / depth;
					nearest = 0f;
					break;
				}
				Place( markers, eye + delta, bounds.Size.z * 0.5f, eye, camera.Up );
				return;
			}
			var x = Vector3.Dot( offset, camera.Right ) / z;
			left = Math.Min( left, x );
			right = Math.Max( right, x );
			top = Math.Max( top, Vector3.Dot( offset, camera.Up ) / z );
			nearest = Math.Min( nearest, z );
		}
		View = camera;
		var plane = Math.Max( depth * 0.8f, nearest - 4f );
		var y = Vector3.Dot( delta, camera.Up ) / depth;
		var anchor = eye + (camera.Forward + camera.Right * ((left + right) * 0.5f) + camera.Up * y) * plane;
		Arrange( markers, anchor, plane, Math.Min( top - y + 2f / depth, 0.22f ) * plane, area, eye, Math.Min( (right - left) * 0.5f, 0.3f ) * plane );
	}

	public void Place( IReadOnlyList<CircuitPortMarker> markers, Vector3 centre, float height, Vector3 eye, Vector3 up )
	{
		var delta = centre - eye;
		var distance = delta.Length;
		if ( distance < 0.1f ) { Rows = 0; return; }
		var forward = delta.Normal;
		if ( MathF.Abs( Vector3.Dot( forward, up ) ) > 0.99f ) up = Vector3.Forward;
		View = Rotation.LookAt( forward, up );
		var inset = Math.Min( distance * 0.2f, height + 4f );
		var depth = distance - inset;
		Arrange( markers, centre - forward * inset, depth, Math.Min( height + 2f, distance * 0.22f ) * depth / distance );
	}

	/// <summary>Hang the cards just above a point on a part too large to sit above.</summary>
	public void PlaceContact( IReadOnlyList<CircuitPortMarker> markers, Vector3 contact, Vector3 eye, Rotation camera, CircuitCardArea area = null )
	{
		var delta = contact - eye;
		var depth = Math.Max( Vector3.Dot( delta, camera.Forward ), 1f );
		// Close to the part, also when it is first seen from afar: nobody should walk through the cards.
		var plane = Math.Max( depth * 0.9f, depth - 16f );
		View = camera;
		var anchor = eye + (camera.Forward + camera.Right * (Vector3.Dot( delta, camera.Right ) / depth) + camera.Up * (Vector3.Dot( delta, camera.Up ) / depth)) * plane;
		Arrange( markers, anchor, plane, 0.04f * plane, area, eye, 0.04f * plane );
	}

	/// <summary>Whether the next placement keeps the present order of the cards, unless they would shrink a lot.</summary>
	public void KeepColumns( bool keep ) => keptWrap = keep && Rows > 0 ? wrap : 0;

	void CopyShape( CircuitPortCardLayout other )
	{
		Rows = other.Rows;
		Columns = other.Columns;
		InputColumns = other.InputColumns;
		Motion = other.Motion;
		wrap = other.wrap;
	}

	/// <summary>Copy a layout, measured from <paramref name="origin"/>.</summary>
	public void Take( CircuitPortCardLayout other, Vector3 origin )
	{
		CopyShape( other );
		Centre = other.Centre - origin;
		View = other.View;
		Unit = other.Unit;
		approach = other.approach;
		side = other.side;
		slide = other.slide;
	}

	/// <summary>Stand between two layouts measured from <paramref name="origin"/>, with the shape of the second.</summary>
	public void Blend( CircuitPortCardLayout from, CircuitPortCardLayout to, float part, Vector3 origin, IReadOnlyList<CircuitPortMarker> markers )
	{
		Take( to, -origin );
		if ( part < 1f )
		{
			Centre = origin + from.Centre + (to.Centre - from.Centre) * part;
			View = Rotation.Slerp( from.View, to.View, part );
			Unit = from.Unit + (to.Unit - from.Unit) * part;
			approach = from.approach + (to.approach - from.approach) * part;
			side = from.side + (to.side - from.side) * part;
			slide = from.slide + (to.slide - from.slide) * part;
		}
		if ( Rows > 0 ) Seat( markers );
	}

	/// <summary>Turn the cards on the spot and size them. Their lower edge stays where it is.</summary>
	public void Face( Rotation view, float size, IReadOnlyList<CircuitPortMarker> markers )
	{
		if ( Rows == 0 ) return;
		var grown = Rows * 0.5f * CellHeight * Unit * (size - 1f);
		View = view;
		Unit *= size;
		Centre += View.Up * grown;
		approach += grown;
		Seat( markers );
	}

	/// <summary>Measure the way from the body to the cards again, as seen from here.</summary>
	public void Toward( Vector3 body, Vector3 eye )
	{
		var way = body - eye;
		var along = Vector3.Dot( way, View.Forward );
		var depth = Vector3.Dot( Centre - eye, View.Forward );
		if ( Rows == 0 || depth <= 0f || along < way.Length * 0.5f || along < 1f ) return;
		var offset = Centre - (eye + way * (depth / along));
		approach = Vector3.Dot( offset, View.Up );
		side = Vector3.Dot( offset, View.Right );
	}

	/// <summary>Fit other ports of the same part in: the size and the lower edge stay.</summary>
	public void Reshape( IReadOnlyList<CircuitPortMarker> markers )
	{
		if ( Rows == 0 || Motion || markers.Count == 0 ) return;
		var inputs = 0;
		for ( var i = 0; i < markers.Count; i++ )
			if ( markers[i].Port.IsInput ) inputs++;
		var before = Rows;
		Rows = Math.Min( wrap, Math.Max( inputs, markers.Count - inputs ) );
		InputColumns = ColumnsFor( inputs, wrap );
		Columns = InputColumns + ColumnsFor( markers.Count - inputs, wrap );
		var grown = (Rows - before) * 0.5f * CellHeight * Unit;
		Centre += View.Up * grown;
		approach += grown;
	}

	/// <summary>Whether every card is in the free part of the view.</summary>
	public bool Inside( CircuitCardArea area, Vector3 eye, Rotation camera, float slack )
	{
		var right = View.Right * (Columns * CellWidth * Unit * 0.5f);
		var up = View.Up * (Rows * CellHeight * Unit * 0.5f);
		return InArea( area, Centre - right - up - eye, camera, slack ) && InArea( area, Centre - right + up - eye, camera, slack ) &&
			InArea( area, Centre + right - up - eye, camera, slack ) && InArea( area, Centre + right + up - eye, camera, slack );
	}

	public bool CentreInside( CircuitCardArea area, Vector3 eye, Rotation camera ) => InArea( area, Centre - eye, camera, 0f );

	static bool InArea( CircuitCardArea area, Vector3 offset, Rotation camera, float slack )
	{
		var depth = Vector3.Dot( offset, camera.Forward );
		if ( depth < 0.1f ) return false;
		var x = Vector3.Dot( offset, camera.Right ) / depth;
		var y = Vector3.Dot( offset, camera.Up ) / depth;
		return x >= area.Left - slack && x <= area.Right + slack && y >= area.Bottom - slack && y <= area.Top + slack;
	}

	// Card size per unit of depth for a grid of this shape: the usual size, or what the area holds.
	float SizeFor( int columns, int rows, CircuitCardArea area )
	{
		var size = Math.Min( Motion ? 0.00116f : 0.00145f, 0.95f / (columns * CellWidth) );
		if ( area is null ) return size;
		size = Math.Min( size, Math.Min( area.Width / (columns * CellWidth), area.Height / (rows * CellHeight) ) );
		// A block pushed down by the header must still end above the view's middle, where the part is.
		var up = Math.Min( -area.Bottom, area.Top );
		if ( up > 0.1f ) size = Math.Min( size, up / (rows * CellHeight) );
		// The crosshair must reach every card before the block's far edge stops at the area's.
		var across = Math.Min( -area.Left, area.Right );
		if ( area.Crosshair && across > 0.1f ) size = Math.Min( size, across / ((columns - 0.5f) * CellWidth) );
		return size;
	}

	static int ColumnsFor( int ports, int rows ) => (ports + rows - 1) / rows;

	// Fewer rows and more columns when a tall block would hang from the area's top over the
	// crosshair. This depends on the area alone, so the cards keep their order while the view moves.
	int WrapFor( int inputs, int outputs, CircuitCardArea area )
	{
		if ( area is not { } free ) return RowsPerColumn;
		var best = RowsPerColumn;
		var bestScore = 0f;
		for ( var rows = RowsPerColumn; rows >= 2; rows-- )
		{
			var score = ScoreFor( inputs, outputs, rows, free );
			if ( score <= bestScore * 1.001f ) continue;
			best = rows;
			bestScore = score;
		}
		return keptWrap > 0 && ScoreFor( inputs, outputs, keptWrap, area ) >= bestScore * 0.75f ? keptWrap : best;
	}

	float ScoreFor( int inputs, int outputs, int rows, CircuitCardArea free )
	{
		var used = Math.Min( rows, Math.Max( inputs, outputs ) );
		var size = SizeFor( ColumnsFor( inputs, rows ) + ColumnsFor( outputs, rows ), used, free );
		return used * CellHeight * size <= free.Top * 1.001f ? size : size * 0.6f;
	}

	void Arrange( IReadOnlyList<CircuitPortMarker> markers, Vector3 anchor, float depth, float baseLift, CircuitCardArea area = null, Vector3 eye = default, float halfWide = 0f )
	{
		var inputs = 0;
		for ( var i = 0; i < markers.Count; i++ )
			if ( markers[i].Port.IsInput ) inputs++;
		var outputs = markers.Count - inputs;
		// One non-selectable title row over three columns of 4, 4 and 2 real outputs.
		Motion = inputs == 0 && outputs == 10 && markers[0].Heading is not null &&
			markers[4].Heading is not null && markers[8].Heading is not null;
		wrap = Motion ? RowsPerColumn : WrapFor( inputs, outputs, area );
		Rows = Motion ? 5 : Math.Min( wrap, Math.Max( inputs, outputs ) );
		InputColumns = ColumnsFor( inputs, wrap );
		Columns = Motion ? 3 : InputColumns + ColumnsFor( outputs, wrap );
		if ( Rows == 0 ) return;
		Unit = depth * SizeFor( Columns, Rows, area );
		approach = baseLift + (Rows * 0.5f + 0.3f) * CellHeight * Unit;
		side = 0f;
		slide = default;
		var natural = approach;
		if ( area is { } free )
		{
			// Slide the block the shortest way into the free area. The ray tests use the same place.
			var width = Columns * CellWidth * Unit * 0.5f;
			var height = Rows * CellHeight * Unit * 0.5f;
			var x = Vector3.Dot( anchor - eye, View.Right );
			var y = Vector3.Dot( anchor - eye, View.Up );
			side = Math.Max( free.Left * depth + width, Math.Min( x, free.Right * depth - width ) ) - x;
			approach = Math.Max( free.Bottom * depth + height, Math.Min( y + approach, free.Top * depth - height ) ) - y;
			if ( Avoid is { Count: > 0 } ) Dodge( free, depth, x, y, width, height, halfWide, baseLift );
			slide = View.Right * side + View.Up * (approach - natural);
		}
		Centre = anchor + View.Up * approach + View.Right * side;
		Seat( markers );
	}

	// Above the part, unless that would cover other devices: then higher, diagonal, beside or below, whichever
	// covers least. The block stays in the free area and off the point it belongs to.
	void Dodge( CircuitCardArea free, float depth, float x, float y, float width, float height, float halfWide, float baseLift )
	{
		var gap = 0.3f * CellHeight * Unit;
		var above = approach;
		var level = side;
		var beside = halfWide + gap + width;
		var rise = Math.Max( free.Top * depth - height - y - above, 0f );
		var best = Covered( depth, x + level, y + above, width, height );
		for ( var i = 0; i < 10 && best > 0f; i++ )
		{
			var right = i < 4 ? level : i == 8 ? beside : i == 9 ? -beside : i % 2 == 0 ? beside : -beside;
			var up = i < 3 ? above + rise * (i + 1) / 3f : i == 3 ? -(baseLift + gap + height) : i < 6 ? above : i < 8 ? 0f : -(baseLift + gap + height);
			right = Math.Max( free.Left * depth + width, Math.Min( x + right, free.Right * depth - width ) ) - x;
			up = Math.Max( free.Bottom * depth + height, Math.Min( y + up, free.Top * depth - height ) ) - y;
			if ( MathF.Abs( right ) < width + halfWide * 0.5f && MathF.Abs( up ) < height + baseLift * 0.5f ) continue;
			var covers = Covered( depth, x + right, y + up, width, height );
			// A place further off has to be clearly better.
			if ( covers > 0f && covers > best - 0.1f ) continue;
			best = covers;
			side = right;
			approach = up;
		}
	}

	// How much of the block lies over other devices, as a share of the block, with a little room around them.
	float Covered( float depth, float x, float y, float width, float height )
	{
		var sum = 0f;
		for ( var i = 0; i < Avoid.Count; i++ )
		{
			var other = Avoid[i];
			var across = Math.Min( (x + width) / depth, other.Right + 0.01f ) - Math.Max( (x - width) / depth, other.Left - 0.01f );
			var high = Math.Min( (y + height) / depth, other.Top + 0.01f ) - Math.Max( (y - height) / depth, other.Bottom - 0.01f );
			if ( across > 0f && high > 0f ) sum += across * high * depth * depth / (4f * width * height);
		}
		return sum;
	}

	void Seat( IReadOnlyList<CircuitPortMarker> markers )
	{
		for ( var i = 0; i < markers.Count; i++ )
		{
			var card = markers[i];
			var column = ColumnOf( card );
			var row = Motion ? 1 + card.Column % 4 : card.Column % wrap;
			card.Position = Centre + View.Right * ((column + 0.5f - Columns * 0.5f) * CellWidth * Unit)
				+ View.Up * ((Rows * 0.5f - row - 0.5f) * CellHeight * Unit);
		}
	}

	float PlaneDistance( Ray ray )
	{
		if ( Rows == 0 ) return 0f;
		var dot = Vector3.Dot( ray.Forward, View.Forward );
		return dot > 0.001f ? Vector3.Dot( Centre - ray.Position, View.Forward ) / dot : 0f;
	}

	// Keep the whole card rectangle and the approach from the body centre.
	// Empty cells and the gap keep the UI visible but never select a port.
	// A margin, as a slope from the eye, widens the rectangle.
	public float Reach( Ray ray, float margin = 0f )
	{
		var distance = PlaneDistance( ray );
		if ( distance <= 0f ) return 0f;
		var offset = ray.Project( distance ) - Centre;
		var x = Vector3.Dot( offset, View.Right );
		var y = Vector3.Dot( offset, View.Up );
		var width = Columns * CellWidth * Unit * 0.5f;
		var height = Rows * CellHeight * Unit * 0.5f;
		margin *= distance;
		if ( x < Math.Min( -width, -side ) - margin || x > Math.Max( width, -side ) + margin || y > Math.Max( height, -approach ) + margin ) return 0f;
		return y >= Math.Min( -height, -approach ) - margin - 0.001f ? distance : 0f;
	}

	/// <summary>
	/// Whether the aim has left the part and its cards. Cards held inside the free area would stay
	/// near the crosshair for ever, so this measures from where they would hang without the area.
	/// </summary>
	public bool Lost( IReadOnlyList<CircuitPortMarker> markers, Vector3 centre, float height, Ray ray, CircuitCardArea area = null )
	{
		if ( Reach( ray ) > 0f && area is not { Crosshair: true } ) return false;
		if ( Reach( ray ) > 0f && slide.Length < 0.01f ) return false;
		var offset = centre - ray.Position;
		var along = Vector3.Dot( offset, ray.Forward );
		if ( along <= 0f ) return true;
		var radius = height + CircuitPortPick.RowLift + CircuitPortPick.RowHeight;
		for ( var i = 0; i < markers.Count; i++ ) radius = Math.Max( radius, (markers[i].Position - slide).Distance( centre ) );
		return (offset - ray.Forward * along).Length > radius + CircuitPortPick.MinTolerance + along * CircuitPortPick.ToleranceSlope;
	}

	public float CardDepth( Ray ray )
	{
		var distance = PlaneDistance( ray );
		if ( distance <= 0f ) return 0f;
		var offset = ray.Project( distance ) - Centre;
		return MathF.Abs( Vector3.Dot( offset, View.Right ) ) <= Columns * CellWidth * Unit * 0.5f &&
			MathF.Abs( Vector3.Dot( offset, View.Up ) ) <= Rows * CellHeight * Unit * 0.5f ? distance : 0f;
	}

	public CircuitPortMarker Pick( IReadOnlyList<CircuitPortMarker> markers, Ray ray )
	{
		var distance = PlaneDistance( ray );
		if ( distance <= 0f ) return null;
		var point = ray.Project( distance );
		for ( var i = 0; i < markers.Count; i++ )
		{
			var diff = point - markers[i].Position;
			if ( MathF.Abs( Vector3.Dot( diff, View.Right ) ) <= CellWidth * Unit * 0.5f &&
				MathF.Abs( Vector3.Dot( diff, View.Up ) ) <= CellHeight * Unit * 0.5f ) return markers[i];
		}
		return null;
	}
}
