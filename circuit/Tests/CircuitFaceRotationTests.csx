/// <summary>Check mounted screen text stays inside the glass at oblique angles.</summary>
public static class CircuitFaceRotationTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		var camera = scene.Camera;
		if ( !camera.IsValid() ) return "A playing camera is required";
		var rig = new CircuitTestRig();
		var pool = CircuitLookPanels.Ensure( scene );
		var view = camera.WorldRotation;
		var centre = camera.WorldPosition + view.Forward * 90f + view.Up * 3;
		var face = Rotation.LookAt( -view.Forward, view.Up );
		try
		{
			var text = Place( check, rig, "display.text_screen", new Transform( centre - view.Right * 28, face ) );
			var rolled = face * new Angles( 0, 0, 25 ).ToRotation();
			var console = Place( check, rig, "display.console_screen", new Transform( centre + view.Right * 28, rolled ) );
			if ( !text.IsValid() || !console.IsValid() ) return check.Result();

			text.Shown = "L > R";
			console.Shown = "01 READY\n02 GO >";
			Refresh( pool );
			CheckFace( check, pool, text, text.Shown );
			var live = CheckFace( check, pool, console, console.Shown );
			console.Shown = "";
			Refresh( pool );
			var idle = CheckFace( check, pool, console, CircuitLooks.Metadata( console.CatalogId ).Name );
			check.True( live.IsValid() && idle == live, "idle Console name uses the same fixed face renderer" );

			var go = console.GameObject;
			go.WorldRotation = face * new Angles( 0, 0, -19 ).ToRotation();
			go.WorldScale *= 1.5f;
			console.Shown = "READY";
			Refresh( pool );
			var resumed = CheckFace( check, pool, console, console.Shown );
			check.True( resumed.IsValid() && resumed == live, "live Console reuses its renderer after changing size and roll" );
		}
		finally
		{
			rig.Dispose();
			pool.Refresh();
		}
		return check.Result();
	}

	static CircuitScreen Place( CircuitCheck check, CircuitTestRig rig, string id, Transform surface )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = id, Surface = surface } );
		check.True( result.Ok && result.Object.IsValid(), id + " placed: " + result.Reason );
		var root = rig.Keep( result.Object );
		if ( !root.IsValid() ) return null;
		root.Enabled = true;
		var screen = root.GetComponent<CircuitScreen>();
		check.True( screen.IsValid(), id + " has a screen" );
		return screen;
	}

	static TextRenderer CheckFace( CircuitCheck check, CircuitLookPanels pool, CircuitScreen screen, string expected )
	{
		var go = screen.GameObject;
		var body = go.GetComponent<ModelRenderer>();
		var label = screen.CatalogId;
		check.True( body.IsValid() && body.Model is not null && !body.Model.IsError &&
			body.Model.Name == "circuit/field/monitor.vmdl", label + " has the mounted screen housing" );
		if ( !body.IsValid() || body.Model is null || body.Model.IsError ) return null;

		var rotation = go.WorldRotation;
		var bounds = body.Model.Bounds;
		var front = bounds.Center + Vector3.Forward * (bounds.Size.x * 0.5f) + Vector3.Up * 0.55f;
		var centre = go.WorldTransform.PointToWorld( front ) + rotation.Forward * 0.035f;
		check.Equal( expected, pool.TextFor( go ), label + " publishes its complete text" );
		foreach ( var holder in pool.GameObject.Children )
		{
			if ( !holder.Active || holder.WorldPosition.Distance( centre ) > 0.01f ) continue;
			var renderer = holder.GetComponent<TextRenderer>();
			if ( !renderer.IsValid() || renderer.TextScope.Text != expected ) continue;
			check.True( renderer.Billboard == TextRenderer.BillboardMode.None, label + " text stays fixed to the glass" );
			check.Near( -rotation.Forward, holder.WorldRotation.Forward, 0.001f, label + " text faces outward" );
			check.Near( rotation.Up, holder.WorldRotation.Up, 0.001f, label + " text follows housing roll" );
			var extent = renderer.TextScope.Measure();
			check.True( extent.x * holder.WorldScale.y <= (bounds.Size.y - 1.4f) * go.WorldScale.y + 0.01f &&
				extent.y * holder.WorldScale.z <= (bounds.Size.z - 2.5f) * go.WorldScale.z + 0.01f,
				label + " complete content stays inside the glass" );
			return renderer;
		}
		check.True( false, label + " has no active text on the measured glass plane" );
		return null;
	}

	static void Refresh( CircuitLookPanels pool )
	{
		var passes = CircuitWireRegistry.State().Objects.Count / CircuitLookPanels.RefreshPerFrame + 3;
		for ( var i = 0; i < passes; i++ ) pool.Refresh();
	}
}
