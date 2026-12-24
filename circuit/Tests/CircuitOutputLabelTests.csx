/// <summary>Check real on-body instrument readouts and retirement of pooled text.</summary>
public static class CircuitOutputLabelTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		var camera = scene?.Camera;
		if ( !camera.IsValid() ) return "A playing camera is required";

		var rig = new CircuitTestRig();
		var pool = CircuitLookPanels.Ensure( scene );
		var view = camera.WorldRotation;
		var centre = camera.WorldPosition + view.Forward * 120f + view.Up * 20f;
		var face = Rotation.LookAt( -view.Forward, view.Up ) * new Angles( 0, 0, 24 ).ToRotation();
		try
		{
			var hydraulic = Place( check, rig, "physics.hydraulic", centre, face );
			if ( !hydraulic.IsValid() ) return check.Result();
			hydraulic.GetComponent<CircuitComponent>().RunEvaluate();
			Refresh( pool );
			var idle = CheckReadout( check, pool, hydraulic, "IDLE", 1.52f, 1.04f, 0.72f );
			if ( !idle.IsValid() ) return check.Result();
			check.True( idle.TextScope.Outline.Enabled && idle.TextScope.Outline.Color == Color.Black, "hydraulic ink has a dark outline" );
			check.Near( 1f, idle.TextScope.Outline.Size, 0.01f, "hydraulic outline width" );
			var idleHolder = idle.GameObject;
			var away = view.Forward * (CircuitLookPanels.Distance + 100f);
			hydraulic.WorldPosition += away;
			pool.Refresh();
			check.True( pool.TextFor( hydraulic ) is null && !idleHolder.Active, "out-of-range hydraulic immediately retires its readout" );

			var root = Place( check, rig, "input.constant", centre - view.Right * 25f, face );
			if ( !root.IsValid() ) return check.Result();
			var constant = root.GetComponent<CircuitConstant>();
			constant.Value = 42;
			constant.RunEvaluate();
			Refresh( pool );
			var model = root.GetComponent<ModelRenderer>()?.Model;
			if ( model is null || model.IsError ) return check.Result();
			var bounds = model.Bounds;
			var width = bounds.Size.y - 2.48f;
			var height = bounds.Size.z * 0.34f;
			var reading = CheckReadout( check, pool, root, "42", width, height );
			check.True( reading.IsValid() && reading == idle && !reading.TextScope.Outline.Enabled,
				"the reused renderer clears the previous outline" );
			if ( reading.IsValid() )
				check.Equal( new Color( 0.52f, 1f, 0.71f ), reading.TextScope.TextColor, "constant uses the instrument ink" );
			constant.Value = -56;
			constant.RunEvaluate();
			Refresh( pool );
			check.True( CheckReadout( check, pool, root, "-56", width, height ) == reading, "live value updates the same fitted slot" );
			var count = pool.GameObject.Children.Count();

			var near = root.WorldPosition;
			root.WorldPosition += away;
			pool.Refresh();
			check.True( pool.TextFor( root ) is null && (!reading.IsValid() || !reading.GameObject.Active), "leaving range immediately removes the old ink" );
			root.WorldPosition = near;
			Refresh( pool );
			check.True( CheckReadout( check, pool, root, "-56", width, height ).IsValid(), "returning restores ink at the original face" );
			check.Equal( count, pool.GameObject.Children.Count(), "returning readouts reuse the fixed pool" );

			var lamp = Place( check, rig, "display.lamp", centre + view.Right * 25f, face );
			var indicator = Place( check, rig, "display.indicator", centre + view.Right * 45f, face );
			Refresh( pool );
			check.True( lamp.IsValid() && indicator.IsValid() && pool.TextFor( lamp ) is null && pool.TextFor( indicator ) is null,
				"authored lamp and indicator emit no floating name overlays" );
		}
		finally
		{
			rig.Dispose();
			pool.Refresh();
		}
		return check.Result();
	}

	static GameObject Place( CircuitCheck check, CircuitTestRig rig, string id, Vector3 point, Rotation rotation )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = id, Surface = new Transform( point, rotation )
		} );
		check.True( result.Ok && result.Object.IsValid(), id + " placed: " + result.Reason );
		var root = rig.Keep( result.Object );
		if ( !root.IsValid() ) return root;
		root.Enabled = true;
		var renderer = root.GetComponent<ModelRenderer>();
		check.True( renderer.IsValid() && renderer.Model is not null && !renderer.Model.IsError &&
			renderer.Model.Name == CircuitField.PathFor( id ), id + " uses its exact mounted field body" );
		return root;
	}

	static TextRenderer CheckReadout( CircuitCheck check, CircuitLookPanels pool, GameObject root, string text, float width, float height, float rise = 0f )
	{
		var model = root.GetComponent<ModelRenderer>()?.Model;
		if ( model is null || model.IsError ) return null;
		var front = model.Bounds.Center.x + model.Bounds.Size.x * 0.5f;
		var position = root.WorldTransform.PointToWorld( new Vector3( front, 0, rise ) ) + root.WorldRotation.Forward * 0.035f;
		check.Equal( text, pool.TextFor( root ), "readout shows the live contents" );
		foreach ( var holder in pool.GameObject.Children )
		{
			if ( !holder.Active || holder.WorldPosition.Distance( position ) > 0.01f ) continue;
			var renderer = holder.GetComponent<TextRenderer>();
			if ( !renderer.IsValid() || renderer.TextScope.Text != text ) continue;
			check.True( renderer.Billboard == TextRenderer.BillboardMode.None, "instrument ink stays on its face" );
			check.Near( -root.WorldRotation.Forward, holder.WorldRotation.Forward, 0.001f, "instrument ink faces outward" );
			check.Near( root.WorldRotation.Up, holder.WorldRotation.Up, 0.001f, "instrument ink retains housing roll" );
			var extent = renderer.TextScope.Measure();
			check.True( extent.x * holder.WorldScale.y <= width * root.WorldScale.y + 0.01f &&
				extent.y * holder.WorldScale.z <= height * root.WorldScale.z + 0.01f, "readout fits its glass" );
			return renderer;
		}
		check.True( false, "no active readout at the authored instrument face" );
		return null;
	}

	static void Refresh( CircuitLookPanels pool )
	{
		var passes = CircuitWireRegistry.State().Objects.Count / CircuitLookPanels.RefreshPerFrame + 3;
		for ( var i = 0; i < passes; i++ ) pool.Refresh();
	}
}
