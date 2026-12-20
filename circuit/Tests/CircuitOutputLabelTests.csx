/// <summary>Checks the positions of pooled name labels on placed Circuit outputs.</summary>
public static class CircuitOutputLabelTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		var camera = scene?.Camera;
		if ( !camera.IsValid() ) return "A playing harness camera is required";

		var rig = new CircuitTestRig();
		var pool = CircuitLookPanels.Ensure( scene );
		var view = camera.WorldRotation;
		var centre = camera.WorldPosition + view.Forward * 120f + view.Up * 20f;
		var face = Rotation.LookAt( -view.Forward, view.Up );
		try
		{
			var lamp = Place( check, rig, "display.lamp", centre - view.Right * 40f, face );
			var indicator = Place( check, rig, "display.indicator", centre + view.Right * 40f, face );
			var gate = Place( check, rig, "gate.add", centre, face );
			Refresh( pool );
			CheckAbove( check, pool, lamp, "display.lamp" );
			CheckAbove( check, pool, indicator, "display.indicator" );
			CheckGateTurnover( check, pool, gate, view.Forward );
		}
		finally
		{
			rig.Dispose();
			pool.Refresh();
		}
		return check.Result();
	}

	static GameObject Place( CircuitCheck check, CircuitTestRig rig, string id, Vector3 point, Rotation face )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = id, Surface = new Transform( point, face )
		} );
		check.True( result.Ok && result.Object.IsValid(), $"{id} was placed through the spawner" );
		var root = rig.Keep( result.Object );
		if ( root.IsValid() ) root.Enabled = true;
		return root;
	}

	static void CheckAbove( CircuitCheck check, CircuitLookPanels pool, GameObject root, string id )
	{
		if ( !root.IsValid() ) return;
		var look = CircuitLooks.Find( id );
		var holder = FindHolder( check, pool, root, look );
		if ( !holder.IsValid() ) return;
		var height = Vector3.Dot( holder.WorldPosition - root.WorldPosition, root.WorldRotation.Up );
		check.True( height > look.Size.z * 0.5f,
			$"{look.Name} label is above its silhouette (height {height:0.00}, top {look.Size.z * 0.5f:0.00})" );
	}

	static GameObject FindHolder( CircuitCheck check, CircuitLookPanels pool, GameObject root, CircuitLookEntry look )
	{
		check.Equal( look.Name, pool.TextFor( root ), $"{look.Name} has its pooled name" );
		var rotation = root.WorldRotation;
		foreach ( var holder in pool.GameObject.Children )
		{
			if ( !holder.Enabled ) continue;
			var offset = holder.WorldPosition - root.WorldPosition;
			if ( Math.Abs( Vector3.Dot( offset, rotation.Right ) ) > 0.01f ) continue;
			var depth = Vector3.Dot( offset, rotation.Forward );
			if ( depth < -0.01f || depth > look.Size.y + 2f ) continue;
			if ( Math.Abs( Vector3.Dot( offset, rotation.Up ) ) > look.Size.z + look.NameSize ) continue;
			var renderer = holder.Components.Get<TextRenderer>( FindMode.EverythingInSelf );
			if ( !renderer.IsValid() ) continue;
			check.True( renderer.Billboard == TextRenderer.BillboardMode.Always, $"{look.Name} still billboards" );
			return holder;
		}

		check.True( false, $"no active holder on the {look.Name} centreline" );
		return null;
	}

	static void CheckGateTurnover( CircuitCheck check, CircuitLookPanels pool, GameObject gate, Vector3 forward )
	{
		if ( !gate.IsValid() ) return;
		var look = CircuitLooks.Find( "gate.add" );
		var holder = FindHolder( check, pool, gate, look );
		if ( !holder.IsValid() ) return;
		var rotation = gate.WorldRotation;
		var near = gate.WorldPosition;
		var expected = near + rotation.Forward * (look.Size.y * 0.5f + 0.5f);
		check.Near( expected, holder.WorldPosition, 0.01f, "the unrelated gate name keeps its front-centre placement" );
		var count = pool.GameObject.Children.Count();

		gate.WorldPosition = near + forward * (CircuitLookPanels.Distance + 100f);
		pool.Refresh();
		check.True( pool.TextFor( gate ) is null, "the gate's label is released on the first refresh out of range" );
		check.True( !holder.IsValid() || !holder.Enabled || holder.WorldPosition.Distance( expected ) > 0.01f,
			"no stale enabled gate holder remains at its old position" );

		gate.WorldPosition = near;
		Refresh( pool );
		var returned = FindHolder( check, pool, gate, look );
		if ( returned.IsValid() ) check.Near( expected, returned.WorldPosition, 0.01f, "the gate name returns to the same position" );
		check.Equal( count, pool.GameObject.Children.Count(), "returning the gate uses the existing pool" );
	}

	static void Refresh( CircuitLookPanels pool )
	{
		var passes = CircuitWireRegistry.State().Objects.Count / CircuitLookPanels.RefreshPerFrame + 3;
		for ( var i = 0; i < passes; i++ ) pool.Refresh();
	}
}
