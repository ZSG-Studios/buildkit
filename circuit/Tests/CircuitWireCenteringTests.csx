/// <summary>
/// The Wire tool's port cards sit over the rendered model, for every authored body. Each model is
/// put on a real renderer and seen through the scene camera. The card grid is compared with the
/// model's on-screen outline, and the tool itself is aimed at every card to show it drew them there.
/// </summary>
public static class CircuitWireCenteringTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var camera = Game.ActiveScene.Camera;
		check.True( camera.IsValid(), "the scene has a camera" );
		if ( !camera.IsValid() ) return check.Result();

		var rig = new CircuitTestRig();
		var position = camera.WorldPosition;
		var rotation = camera.WorldRotation;
		try
		{
			var tool = rig.Object( "circuit_test_centering_tool" ).AddComponent<CircuitWireTool>( false );
			var eye = new Vector3( 0, 0, 2000 );
			var view = new Angles( 9, 37, 0 ).ToRotation();
			camera.WorldPosition = eye;
			camera.WorldRotation = view;

			var seen = new HashSet<string>();
			var markers = new List<CircuitPortMarker>();
			foreach ( var entry in CircuitCatalog.All() )
			{
				// An extension builds its own body through its own add-on, so the rig cannot spawn it.
				if ( CircuitExtensions.Find( entry.Id ) is not null || CircuitCatalog.Find( entry.Id ) is null ) continue;
				var look = CircuitLooks.Find( entry.Id );
				if ( look is null || seen.Contains( look.ModelPath ) ) continue;
				var model = look.Model();
				if ( model is null || model.IsError ) continue;

				var part = rig.Spawn( entry.Id );
				CircuitPortPick.BuildCards( part, markers );
				if ( markers.Count == 0 ) continue;
				seen.Add( look.ModelPath );
				part.GameObject.GetOrAddComponent<ModelRenderer>().Model = model;

				// Upright, turned and rolled on its surface, to each side of the screen.
				foreach ( var tilt in new[] { new Angles( 0, 0, 0 ), new Angles( 25, 35, 0 ), new Angles( 0, -20, 90 ) } )
				foreach ( var side in new[] { -1f, 1f } )
				foreach ( var far in new[] { 1f, 3f } )
				{
					var label = $"{entry.Id} tilt {tilt} side {side} far {far}";
					var scale = CircuitLooks.Place( new Transform( eye, Rotation.Identity ), look ).Scale;
					var radius = model.Bounds.Size.Length * MathF.Abs( scale.z ) * 0.5f;
					// Far enough that the lift is not capped, as it is for a huge body right at the eye.
					var distance = MathF.Max( 96f, radius * 8f ) * far;
					var surface = new Transform( eye + (view.Forward + view.Right * (side * 0.3f) - view.Up * 0.1f) * distance,
						Rotation.LookAt( -view.Forward, view.Up ) * tilt.ToRotation() );
					part.GameObject.WorldTransform = CircuitLooks.Place( surface, look );
					CheckPose( check, tool, part, markers, model.Bounds, eye, view, label );
				}

				tool.Aim( default );
				part.GameObject.Destroy();
			}
			check.True( seen.Count >= 5, "several authored bodies were checked, got " + seen.Count );
			return check.Result();
		}
		finally
		{
			camera.WorldPosition = position;
			camera.WorldRotation = rotation;
			rig.Dispose();
		}
	}

	static void CheckPose( CircuitCheck check, CircuitWireTool tool, CircuitComponent part,
		List<CircuitPortMarker> markers, BBox bounds, Vector3 eye, Rotation view, string label )
	{
		Vector3 Screen( Vector3 world )
		{
			var offset = world - eye;
			var z = Vector3.Dot( offset, view.Forward );
			return new Vector3( Vector3.Dot( offset, view.Right ) / z, Vector3.Dot( offset, view.Up ) / z, z );
		}

		// The model's outline on screen.
		var transform = part.GameObject.WorldTransform;
		var modelLeft = float.MaxValue;
		var modelRight = float.MinValue;
		var modelTop = float.MinValue;
		var modelNear = float.MaxValue;
		for ( var i = 0; i < 8; i++ )
		{
			var corner = Screen( transform.PointToWorld( new Vector3( (i & 1) == 0 ? bounds.Mins.x : bounds.Maxs.x,
				(i & 2) == 0 ? bounds.Mins.y : bounds.Maxs.y, (i & 4) == 0 ? bounds.Mins.z : bounds.Maxs.z ) ) );
			modelLeft = MathF.Min( modelLeft, corner.x );
			modelRight = MathF.Max( modelRight, corner.x );
			modelTop = MathF.Max( modelTop, corner.y );
			modelNear = MathF.Min( modelNear, corner.z );
		}

		var layout = new CircuitPortCardLayout();
		layout.PlaceProjected( markers, bounds, transform, eye, view );
		var halfWide = CircuitPortCardLayout.CellWidth * layout.Unit * 0.5f;
		var halfHigh = CircuitPortCardLayout.CellHeight * layout.Unit * 0.5f;
		var left = float.MaxValue;
		var right = float.MinValue;
		var bottom = float.MaxValue;
		var furthest = 0f;
		foreach ( var card in markers )
		{
			var low = Screen( card.Position - layout.View.Right * halfWide - layout.View.Up * halfHigh );
			var high = Screen( card.Position + layout.View.Right * halfWide - layout.View.Up * halfHigh );
			left = MathF.Min( left, low.x );
			right = MathF.Max( right, high.x );
			bottom = MathF.Min( bottom, low.y );
			furthest = MathF.Max( furthest, low.z );
		}

		check.Near( (modelLeft + modelRight) * 0.5f, (left + right) * 0.5f, 0.001f, label + " cards centred on the model" );
		check.True( bottom > modelTop, $"{label} cards clear the top of the model ({bottom} over {modelTop})" );
		check.True( bottom - modelTop < 0.06f, $"{label} cards stay close above the model (gap {bottom - modelTop})" );
		check.True( furthest < modelNear, label + " cards are in front of the model" );

		// The tool must pick each port at its card's centre and just inside its corners.
		foreach ( var card in markers )
		foreach ( var spot in new[] { new Vector2( 0, 0 ), new Vector2( -0.9f, -0.9f ), new Vector2( 0.9f, -0.9f ),
			new Vector2( -0.9f, 0.9f ), new Vector2( 0.9f, 0.9f ) } )
		{
			var point = card.Position + layout.View.Right * (halfWide * spot.x) + layout.View.Up * (halfHigh * spot.y);
			tool.AimAtPorts( part, new Ray( eye, view.Forward ) );
			tool.AimAtPorts( null, new Ray( eye, (point - eye).Normal ) );
			check.True( tool.Aimed == part && tool.AimedPort == card.Port, $"{label} tool picks {card.Port.Id} at {spot}" );
		}
	}
}
