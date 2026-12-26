/// <summary>One thing the debug view drew this frame.</summary>
public sealed class CircuitDebugMark
{
	public CircuitComponent Part;
	public Vector3 From;
	public Vector3 To;
	public bool Hit;
}

/// <summary>What the last frame drew, kept so it can be checked.</summary>
public sealed class CircuitDebugFrame
{
	/// <summary>Traced lines: beams and sight lines. Hit is true when something stopped or was reached.</summary>
	public readonly List<CircuitDebugMark> Lines = new();

	/// <summary>Range spheres, centred on From, with To.x as the radius.</summary>
	public readonly List<CircuitDebugMark> Spheres = new();

	public int Searches;

	/// <summary>Where the port cards are while this draw runs, or null when none show.</summary>
	public CircuitDebugCover Cover;

	public void Clear()
	{
		Lines.Clear();
		Spheres.Clear();
		Searches = 0;
	}
}

/// <summary>
/// Local Wire overlay for every part that traces or searches: lasers with their hit points,
/// range spheres, sight lines and a label naming the source. Draws only, on this machine.
/// </summary>
public static class CircuitDebugView
{
	public const int MaxParts = 64;
	public const float DrawRange = 1500;
	public const int MaxSightLines = 16;
	public const int MaxSearchParts = 8;
	const int Segments = 48;

	static readonly CircuitDebugFrame frame = new();

	public static CircuitDebugFrame Last() => frame;


	/// <summary>Every part near the camera. The Wire tool calls this once a frame while held.</summary>
	public static void DrawHeld( Scene scene )
	{
		frame.Clear();
		if ( scene is null || !scene.Camera.IsValid() ) return;
		var eye = scene.Camera.WorldPosition;
		var drawn = 0;
		foreach ( var id in CircuitWireRegistry.State().Ids )
		{
			var go = CircuitWireRegistry.Find( id );
			if ( go is null || go.IsDestroyed || go.Scene != scene || go.WorldPosition.DistanceSquared( eye ) > DrawRange * DrawRange ) continue;
			if ( !Draw( go.GetComponent<CircuitComponent>(), false ) ) continue;
			if ( ++drawn >= MaxParts ) break;
		}
	}

	/// <summary>One part, brighter and in more detail when it is the aimed or pinned one.</summary>
	public static bool Draw( CircuitComponent part, bool focus )
	{
		if ( !part.IsValid() || !part.Active || part.GameObject.IsDestroyed ) return false;
		if ( part is CircuitVectorThruster thruster )
		{
			Arrow( thruster, focus );
			return true;
		}
		var reach = CircuitRangeGuide.Reach( part );
		if ( !float.IsFinite( reach ) || reach <= 0 ) return false;

		var color = Tone( part ).WithAlpha( focus ? 1f : 0.7f );
		if ( CircuitRangeGuide.Directional( part ) ) Beam( part, reach, color, focus );
		else if ( part is CircuitTargetFinder finder ) Finder( finder, reach, color, focus );
		else if ( part is CircuitZone zone ) Zone( zone, reach, color, focus );
		else Area( part, reach, color, focus );
		return true;
	}

	// Which way a positive Thrust pushes. The arrow turns round when Thrust is negative.
	static void Arrow( CircuitVectorThruster part, bool focus )
	{
		Color tone = "#ff5a4f";
		var color = tone.WithAlpha( focus ? 1f : 0.7f );
		var from = part.WorldPosition;
		var along = part.WorldRotation.Forward * (part.Thrust < 0 ? -1f : 1f);
		var tip = from + along * 32;
		Laser( part, from, tip, color, focus );
		Laser( part, tip, tip - along * 7 + part.WorldRotation.Right * 4, color, focus );
		Laser( part, tip, tip - along * 7 - part.WorldRotation.Right * 4, color, focus );
		Traced( part, from, tip, false );
		if ( focus ) Label( part, "Push", color );
	}

	static Color Tone( CircuitComponent part )
	{
		if ( part is CircuitRanger ) return "#35d0ff";
		if ( part is CircuitForcer ) return "#ff8a2b";
		if ( part is CircuitWeldLatch ) return "#4ee06a";
		if ( part is CircuitTargetFinder ) return "#d86bff";
		if ( part is CircuitZone ) return "#ff6fae";
		if ( part is CircuitMagnet ) return "#ffd23f";
		if ( part is CircuitDataSocket ) return "#3fe0c5";
		return CircuitLook.Accent;
	}

	static string Name( CircuitComponent part ) => CircuitLooks.Metadata( part.CatalogId )?.Name ?? "Device";

	static void Label( CircuitComponent part, string text, Color color )
	{
		var at = part.WorldPosition + Vector3.Up * 9;
		if ( frame.Cover?.CoversText( at, text.Length ) != true )
			part.Scene.DebugOverlay.Text( at, text, 13, TextFlag.Center, color, overlay: true );
	}

	static void Line( CircuitComponent part, Vector3 from, Vector3 to, Color color )
	{
		var draw = part.Scene.DebugOverlay;
		if ( frame.Cover is null || !frame.Cover.Hidden( from, to, out var enter, out var leave ) )
		{
			draw.Line( from, to, color, overlay: true );
			return;
		}
		if ( enter > 0.001f ) draw.Line( from, Vector3.Lerp( from, to, enter ), color, overlay: true );
		if ( leave < 0.999f ) draw.Line( Vector3.Lerp( from, to, leave ), to, color, overlay: true );
	}

	// Debug lines are one pixel wide, so a laser is a bundle of them.
	static void Laser( CircuitComponent part, Vector3 from, Vector3 to, Color color, bool focus )
	{
		Line( part, from, to, color );
		var direction = (to - from).Normal;
		var side = Vector3.Cross( direction, Math.Abs( direction.z ) > 0.9f ? Vector3.Forward : Vector3.Up ).Normal;
		var up = Vector3.Cross( direction, side ).Normal;
		var width = focus ? 0.35f : 0.2f;
		Line( part, from + side * width, to + side * width, color );
		Line( part, from - side * width, to - side * width, color );
		Line( part, from + up * width, to + up * width, color );
		Line( part, from - up * width, to - up * width, color );
	}

	static void Cross( CircuitComponent part, Vector3 at, float size, Color color )
	{
		Line( part, at - Vector3.Forward * size, at + Vector3.Forward * size, color );
		Line( part, at - Vector3.Right * size, at + Vector3.Right * size, color );
		Line( part, at - Vector3.Up * size, at + Vector3.Up * size, color );
	}

	static void Traced( CircuitComponent part, Vector3 from, Vector3 to, bool hit )
		=> frame.Lines.Add( new CircuitDebugMark { Part = part, From = from, To = to, Hit = hit } );

	// The beam as the host traces it: solid to whatever it touches, faint for the unused length.
	static void Beam( CircuitComponent part, float reach, Color color, bool focus )
	{
		var start = part.WorldPosition;
		var end = start + part.WorldRotation.Forward * reach;
		var trace = CircuitPhysics.Beam( part, reach );
		var stop = trace.Hit ? trace.HitPosition : end;
		Laser( part, start, stop, color, focus );
		if ( trace.Hit )
		{
			Line( part, stop, end, color.WithAlpha( 0.2f ) );
			Line( part, stop, stop + trace.Normal * 10, Color.White );
			if ( frame.Cover?.Covers( stop ) != true ) part.Scene.DebugOverlay.Sphere( new Sphere( stop, 2 ), Color.White, overlay: true );
		}
		else Cross( part, end, 3, color );
		Traced( part, start, stop, trace.Hit );
		Label( part, trace.Hit ? $"{Name( part )}  hit {trace.Distance:0} of {reach:0}" : $"{Name( part )}  clear to {reach:0}", color );

		if ( part is CircuitWeldLatch latch && latch.Joined().IsValid() )
			Laser( part, start, latch.Joined().WorldPosition, Color.Green, focus );
	}

	static void Ring( CircuitComponent part, Vector3 centre, float radius, Vector3 a, Vector3 b, Color color )
	{
		var points = new Vector3[Segments + 1];
		for ( var i = 0; i <= Segments; i++ )
		{
			var turn = i * MathF.PI * 2 / Segments;
			points[i] = centre + (a * MathF.Cos( turn ) + b * MathF.Sin( turn )) * radius;
		}
		if ( frame.Cover is null ) part.Scene.DebugOverlay.Line( points, color, overlay: true );
		else
			for ( var i = 0; i < Segments; i++ ) Line( part, points[i], points[i + 1], color );
	}

	// Three rings read as a sphere without hiding what is inside it.
	static void Ball( CircuitComponent part, float radius, Color color, bool focus )
	{
		var centre = part.WorldPosition;
		var side = color.WithAlpha( focus ? 0.7f : 0.3f );
		Ring( part, centre, radius, Vector3.Forward, Vector3.Right, color );
		Ring( part, centre, radius, Vector3.Forward, Vector3.Up, side );
		Ring( part, centre, radius, Vector3.Right, Vector3.Up, side );
		Line( part, centre, centre + Vector3.Forward * radius, side );
		frame.Spheres.Add( new CircuitDebugMark { Part = part, From = centre, To = new Vector3( radius, 0, 0 ) } );
	}

	static void Area( CircuitComponent part, float reach, Color color, bool focus )
	{
		Ball( part, reach, color, focus );
		var text = $"{Name( part )}  range {reach:0}";
		if ( part is CircuitMagnet magnet )
		{
			foreach ( var body in magnet.Holding )
				if ( body.IsValid() ) Laser( part, part.WorldPosition, body.WorldPosition, color, focus );
		}
		if ( part is CircuitDataSocket socket )
		{
			// A linked plug lets go past twice the plugging range.
			Ring( part, part.WorldPosition, reach * 2, Vector3.Forward, Vector3.Right, Color.Yellow.WithAlpha( 0.5f ) );
			if ( socket.Plug.IsValid() ) Laser( part, part.WorldPosition, socket.Plug.WorldPosition, Color.Green, focus );
		}
		Label( part, text, color );
	}

	// The players in range, by the zone's own sight rule: green counts, red is behind a wall.
	static void Zone( CircuitZone zone, float reach, Color color, bool focus )
	{
		Ball( zone, reach, color, focus );
		if ( !focus && frame.Searches >= MaxSearchParts )
		{
			Label( zone, $"{Name( zone )}  range {reach:0}", color );
			return;
		}
		frame.Searches++;

		var origin = zone.WorldPosition;
		var clear = 0;
		var blocked = 0;
		foreach ( var player in zone.Scene.GetAll<Player>().Take( MaxSightLines ) )
		{
			var body = player.GameObject;
			var middle = CircuitSensorRead.Middle( body );
			if ( middle.Distance( origin ) > reach ) continue;
			var seen = CircuitZone.BodyPoints( body ).Where( x => CircuitZone.Clear( zone, body, x ) ).Take( 1 ).ToList();
			var to = seen.Count > 0 ? seen[0] : middle;
			var tone = seen.Count > 0 ? Color.Green : Color.Red;
			Line( zone, origin, to, tone.WithAlpha( 0.7f ) );
			Cross( zone, to, 4, tone );
			Traced( zone, origin, to, seen.Count > 0 );
			if ( seen.Count > 0 ) clear++; else blocked++;
		}
		Label( zone, $"{Name( zone )}  range {reach:0}  sees {clear}, blocked {blocked}", color );
	}

	// The same candidates and sight rays the finder's search uses: green reached, red blocked.
	static void Finder( CircuitTargetFinder finder, float reach, Color color, bool focus )
	{
		Ball( finder, reach, color, focus );
		if ( !focus && frame.Searches >= MaxSearchParts )
		{
			Label( finder, $"{Name( finder )}  range {reach:0}", color );
			return;
		}
		frame.Searches++;

		var origin = finder.WorldPosition;
		var roots = new List<GameObject>();
		var seen = new HashSet<GameObject>();
		foreach ( var found in finder.Scene.FindInPhysics( new Sphere( origin, reach ) ) )
		{
			var root = found?.Root;
			if ( root is null || !seen.Add( root ) || !finder.Wants( root ) ) continue;
			if ( root.WorldPosition.Distance( origin ) <= reach ) roots.Add( root );
		}
		roots.Sort( ( x, y ) => x.WorldPosition.DistanceSquared( origin ).CompareTo( y.WorldPosition.DistanceSquared( origin ) ) );

		var clear = 0;
		var blocked = 0;
		foreach ( var root in roots.Take( MaxSightLines ) )
		{
			var trace = finder.Scene.Trace.Ray( origin, root.WorldPosition ).IgnoreGameObjectHierarchy( finder.GameObject ).Run();
			var reached = !trace.StartedSolid && (!trace.Hit || trace.GameObject?.Root == root);
			if ( reached )
			{
				// The nearest one it can see is the one it reports.
				if ( clear == 0 ) Laser( finder, origin, root.WorldPosition, Color.Green, focus );
				else Line( finder, origin, root.WorldPosition, Color.Green.WithAlpha( 0.6f ) );
				Cross( finder, root.WorldPosition, clear == 0 ? 8 : 4, Color.Green );
				Traced( finder, origin, root.WorldPosition, true );
				clear++;
			}
			else
			{
				var stop = trace.Hit ? trace.HitPosition : origin;
				Line( finder, origin, stop, Color.Red );
				Line( finder, stop, root.WorldPosition, Color.Red.WithAlpha( 0.25f ) );
				Cross( finder, stop, 3, Color.Red );
				Traced( finder, origin, stop, false );
				blocked++;
			}
		}
		var through = finder.ThroughWalls ? ", through walls on" : "";
		Label( finder, $"{Name( finder )}  range {reach:0}  sees {clear}, blocked {blocked}{through}", color );
	}
}
