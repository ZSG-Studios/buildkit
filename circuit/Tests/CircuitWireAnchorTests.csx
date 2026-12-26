/// <summary>
/// The Wire panel stays in one spot while a device has the focus, moves once when that spot stops
/// working, and keeps the focus through a slip. All of it is maths on a made-up view and clock.
/// </summary>
public static class CircuitWireAnchorTests
{
	static readonly CircuitCardArea Free = new( -0.97f, 0.97f, -0.54f, 0.26f, true );

	public static string Run()
	{
		var check = new CircuitCheck();
		Large( check );
		Small( check );
		Walk( check );
		Menu( check );
		Hold( check );
		Switch( check );
		return check.Result();
	}

	static List<CircuitPortMarker> Cards()
	{
		var ports = new CircuitPorts();
		ports.Input( "A", CircuitType.Number );
		ports.Input( "B", CircuitType.Number );
		ports.Output( "Out", CircuitType.Number );
		var markers = new List<CircuitPortMarker>();
		CircuitPortPick.Build( ports, markers );
		return markers;
	}

	static CircuitPanelView View( Vector3 at, Vector3 half )
	{
		var view = new CircuitPanelView { HasModel = true, Bounds = new BBox( -half, half ), Height = half.z, Area = Free, OnBody = true };
		Put( view, at );
		Look( view, Vector3.Zero, Rotation.Identity );
		return view;
	}

	// A wall of a part, 20 deep, 1200 wide and 300 high.
	static CircuitPanelView Wall() => View( new Vector3( 300, 0, 0 ), new Vector3( 10, 600, 150 ) );

	static void Put( CircuitPanelView view, Vector3 at )
	{
		view.Centre = at;
		view.Model = new Transform( at );
	}

	static void Look( CircuitPanelView view, Vector3 eye, Rotation camera )
	{
		view.Eye = eye;
		view.Camera = camera;
		view.Aim = new Ray( eye, camera.Forward );
	}

	static void Large( CircuitCheck check )
	{
		var markers = Cards();
		var view = Wall();
		var anchor = new CircuitPanelAnchor();
		var shown = new CircuitPortCardLayout();
		anchor.Update( view, markers, shown );
		check.True( anchor.Large && anchor.Moves == 1 && shown.Inside( Free, view.Eye, view.Camera, 0.002f ), "a large part gets one spot, inside the free view" );
		check.Near( 290f, anchor.Spot( view.Centre ).x, 0.1f, "it hangs on the aimed point, not on the middle" );

		// Two seconds of looking around on the part.
		var centre = shown.Centre;
		var unit = shown.Unit;
		var places = markers.Select( x => x.Position ).ToList();
		var still = true;
		for ( var i = 1; i <= 100; i++ )
		{
			view.Now += 0.02;
			Look( view, Vector3.Zero, new Angles( MathF.Cos( i * 0.2f ) * 5f, MathF.Sin( i * 0.3f ) * 12f, 0 ).ToRotation() );
			anchor.Update( view, markers, shown );
			still &= shown.Centre.Distance( centre ) < 0.001f && shown.Unit == unit;
			for ( var card = 0; card < markers.Count; card++ ) still &= markers[card].Position.Distance( places[card] ) < 0.001f;
		}
		check.True( still && anchor.Moves == 1, "looking around moves, resizes and reorders nothing" );

		// The part moves and the cards go along.
		Put( view, view.Centre + Vector3.Up * 5f );
		view.Now += 0.02;
		anchor.Update( view, markers, shown );
		check.True( shown.Centre.Distance( centre + Vector3.Up * 5f ) < 0.01f && anchor.Moves == 1, "the cards ride along with the part" );

		// Another place on the same part, with the old spot out of view.
		var start = shown.Centre;
		var far = new Angles( 0, 50, 0 ).ToRotation();
		Look( view, Vector3.Zero, far );
		var path = new List<Vector3> { start };
		for ( var i = 0; i < 60; i++ )
		{
			view.Now += 0.02;
			anchor.Update( view, markers, shown );
			path.Add( shown.Centre );
		}
		var end = shown.Centre;
		check.True( anchor.Moves == 2, "a spot out of view is chosen again once, got " + anchor.Moves );
		check.True( shown.Inside( Free, view.Eye, view.Camera, 0.002f ), "the new spot is in view" );
		var nearer = true;
		var widest = 0f;
		for ( var i = 1; i < path.Count; i++ )
		{
			nearer &= path[i].Distance( end ) <= path[i - 1].Distance( end ) + 0.01f;
			widest = MathF.Max( widest, path[i].Distance( path[i - 1] ) );
		}
		check.True( nearer && widest < start.Distance( end ) * 0.3f, "the cards glide there without a jump or a way back" );

		for ( var i = 0; i < 60; i++ )
		{
			view.Now += 0.02;
			Look( view, Vector3.Zero, new Angles( 0, 50 + MathF.Sin( i * 0.3f ) * 6f, 0 ).ToRotation() );
			anchor.Update( view, markers, shown );
		}
		check.True( anchor.Moves == 2 && shown.Centre.Distance( end ) < 0.001f, "and stay at the new spot" );

		// The aimed point is hidden but the part is not.
		view.Covered = true;
		Run( view, anchor, markers, shown, 0.4 );
		check.Equal( 3, anchor.Moves, "a covered spot is chosen again" );
	}

	static void Run( CircuitPanelView view, CircuitPanelAnchor anchor, List<CircuitPortMarker> markers, CircuitPortCardLayout shown, double seconds )
	{
		for ( var end = view.Now + seconds; view.Now < end; )
		{
			view.Now += 0.02;
			anchor.Update( view, markers, shown );
		}
	}

	static void Small( CircuitCheck check )
	{
		var markers = Cards();
		var view = View( new Vector3( 96, 10, -5 ), new Vector3( 5, 5, 5 ) );
		var anchor = new CircuitPanelAnchor();
		var shown = new CircuitPortCardLayout();
		var before = new CircuitPortCardLayout();
		before.PlaceProjected( markers, view.Bounds, view.Model, view.Eye, view.Camera, Free );
		anchor.Update( view, markers, shown );
		check.True( !anchor.Large && shown.Centre.Distance( before.Centre ) < 0.001f && shown.Unit == before.Unit, "a small part keeps its place above the body" );
		check.True( anchor.Spot( view.Centre ) == view.Centre, "and is measured from its middle" );

		// Every card can be reached by turning the view, and none of them runs away.
		foreach ( var card in markers )
		{
			for ( var i = 0; i < 60; i++ )
			{
				view.Now += 0.02;
				Look( view, Vector3.Zero, Rotation.LookAt( card.Position.Normal ) );
				view.OnBody = false;
				anchor.Update( view, markers, shown );
			}
			check.True( shown.Pick( markers, view.Aim ) == card && anchor.Moves == 1, "crosshair reaches " + card.Port.Id );
		}
	}

	static void Walk( CircuitCheck check )
	{
		var markers = Cards();
		var view = Wall();
		var anchor = new CircuitPanelAnchor();
		var shown = new CircuitPortCardLayout();
		anchor.Update( view, markers, shown );
		var spot = anchor.Spot( view.Centre );
		var eye = Vector3.Zero;
		for ( var i = 0; i < 50; i++ )
		{
			view.Now += 0.02;
			eye += new Vector3( 0, 5, 0 );
			Look( view, eye, Rotation.LookAt( (spot - eye).Normal ) );
			anchor.Update( view, markers, shown );
		}
		check.Equal( 1, anchor.Moves, "the cards hold still while the player walks round" );
		Run( view, anchor, markers, shown, 1 );
		check.Equal( 2, anchor.Moves, "and turn to the player once after the walk" );

		Look( view, eye - new Vector3( 0, 400, 0 ), Rotation.Identity );
		anchor.Update( view, markers, shown );
		var there = shown.Centre;
		view.Now += 1;
		anchor.Update( view, markers, shown );
		check.True( anchor.Moves == 3 && shown.Centre.Distance( there ) < 0.001f, "a teleport places them at once" );
	}

	static void Menu( CircuitCheck check )
	{
		var markers = Cards();
		var view = View( new Vector3( 96, -40, 0 ), new Vector3( 5, 5, 5 ) );
		var anchor = new CircuitPanelAnchor();
		var shown = new CircuitPortCardLayout();
		anchor.Update( view, markers, shown );
		view.Now += 1;
		anchor.Update( view, markers, shown );
		// The tool menu opens over the right half of the screen, where the cards are.
		view.Area = new CircuitCardArea( -0.97f, 0.2f, -0.54f, 0.26f );
		view.OnBody = false;
		Run( view, anchor, markers, shown, 1.5 );
		check.True( anchor.Moves == 2 && shown.Inside( view.Area, view.Eye, view.Camera, 0.002f ), "the cards move out from under the menu once" );

		// More ports on the same part: same size, same lower edge.
		var unit = shown.Unit;
		var low = Vector3.Dot( shown.Centre, shown.View.Up ) - shown.Rows * 0.5f * CircuitPortCardLayout.CellHeight * unit;
		var ports = new CircuitPorts();
		foreach ( var id in new[] { "A", "B", "C" } ) ports.Input( id, CircuitType.Number );
		ports.Output( "Out", CircuitType.Number );
		CircuitPortPick.Build( ports, markers );
		anchor.Reshape( markers );
		view.Now += 0.02;
		anchor.Update( view, markers, shown );
		check.Near( low, Vector3.Dot( shown.Centre, shown.View.Up ) - shown.Rows * 0.5f * CircuitPortCardLayout.CellHeight * unit, 0.01f, "a new port keeps the lower edge" );
		check.True( shown.Unit == unit && anchor.Moves == 2, "and the size" );
	}

	static void Hold( CircuitCheck check )
	{
		var markers = Cards();
		var view = View( new Vector3( 96, 0, 0 ), new Vector3( 5, 5, 5 ) );
		var anchor = new CircuitPanelAnchor();
		var shown = new CircuitPortCardLayout();
		anchor.Update( view, markers, shown );
		view.OnBody = false;
		Look( view, Vector3.Zero, new Angles( 0, 4, 0 ).ToRotation() );
		check.True( anchor.Near( view, markers, shown ), "just off the edge still counts" );
		Look( view, Vector3.Zero, Rotation.LookAt( (shown.Centre * 0.5f + view.Centre * 0.5f).Normal ) );
		check.True( anchor.Near( view, markers, shown ), "so does the way to the cards" );
		Look( view, Vector3.Zero, new Angles( 0, 55, 0 ).ToRotation() );
		check.True( !anchor.Near( view, markers, shown ) && !anchor.Behind( view, shown ), "looking elsewhere does not" );
		Look( view, Vector3.Zero, new Angles( 0, 150, 0 ).ToRotation() );
		check.True( anchor.Behind( view, shown ), "turning round ends it" );

		check.True( CircuitPanelAnchor.Crosses( view.Bounds, view.Model, new Ray( Vector3.Zero, Vector3.Forward ), 0f, out float distance ), "the ray meets the box" );
		check.Near( 91f, distance, 0.01f, "at its near side" );
		var beside = new Ray( new Vector3( 0, 6, 0 ), Vector3.Forward );
		check.True( !CircuitPanelAnchor.Crosses( view.Bounds, view.Model, beside, 0f, out float miss ) && CircuitPanelAnchor.Crosses( view.Bounds, view.Model, beside, 2f, out miss ), "a grown box catches a near miss" );

		var grip = new CircuitPanelGrip();
		var aim = new Ray( Vector3.Zero, Vector3.Forward );
		grip.Reset( 0 );
		grip.Touch( aim, true, 0 );
		check.True( grip.Holds( false, false, 0.2 ), "a short slip keeps the panel" );
		grip.Touch( aim, true, 0.25 );
		check.True( grip.Holds( false, false, 0.5 ), "coming back starts over" );
		check.True( !grip.Holds( false, false, 0.7 ), "looking away for a moment ends it" );
		grip.Touch( aim, true, 1 );
		check.True( !grip.Holds( false, true, 1.02 ), "turning round ends it at once" );
		grip.Touch( aim, true, 2 );
		for ( var now = 2.1; now < 5; now += 0.1 ) grip.Holds( true, false, now );
		check.True( grip.Holds( false, false, 5.1 ), "a gap in the part never ends it" );
	}

	static void Switch( CircuitCheck check )
	{
		var next = Guid.NewGuid();
		var on = new Ray( Vector3.Zero, Vector3.Forward );
		var edge = new Ray( Vector3.Zero, new Angles( 0, 0.3f, 0 ).ToRotation().Forward );
		var clear = new Ray( Vector3.Zero, new Angles( 0, 2, 0 ).ToRotation().Forward );
		var grip = new CircuitPanelGrip();
		grip.Reset( 0 );
		grip.Touch( on, true, 0 );
		check.True( grip.Moves( next, clear, false, 0.02 ), "a clear aim at another device moves at once" );
		grip.Touch( on, true, 1 );
		check.True( grip.Moves( next, edge, true, 1.02 ), "so does a click" );

		var moved = false;
		for ( var i = 0; i < 100; i++ )
		{
			var now = 2 + i * 0.02;
			if ( i % 4 == 0 ) grip.Touch( on, true, now );
			else moved |= grip.Moves( next, edge, false, now );
		}
		check.True( !moved, "shaking on the edge between two devices does not flicker" );

		grip.Touch( on, true, 10 );
		check.True( !grip.Moves( next, edge, false, 10.02 ) && !grip.Moves( next, edge, false, 10.08 ) && grip.Moves( next, edge, false, 10.16 ), "resting on the edge of a neighbour goes there" );
	}
}
