/// <summary>
/// What parts look like: the look table covers every catalogue entry with a model the engine
/// ships, a placed part of each family gets its model, tint and size, the placement helpers agree
/// with the spawner, a lamp lights, and the pooled panels show names and screen faces only near
/// the camera (a part far away has none until it is near).
/// </summary>
public static class CircuitLookTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Stage( check, "Table", () => Table( check ) );
			Stage( check, "Placement", () => Placement( check ) );
			Stage( check, "Families", () => Families( check, rig ) );
			Stage( check, "Ghost", () => Ghost( check ) );
			Stage( check, "Lamp", () => LampLight( check, rig ) );
			Stage( check, "Panels", () => Panels( check, rig ) );
			Stage( check, "Far", () => PanelsFar( check, rig ) );
			Stage( check, "Faces", () => Faces( check, rig ) );
			Stage( check, "Pool", () => Pool( check, rig ) );
			Stage( check, "PoolDistanceBand", () => PoolDistanceBand( check, rig ) );
		}
		finally
		{
			CircuitHost.Limits().Reset();
			rig.Dispose();
		}

		return check.Result();
	}

	static void Stage( CircuitCheck check, string name, System.Action run )
	{
		try
		{
			run();
		}
		catch ( Exception exception )
		{
			var detail = exception.Message;
			var inner = exception.InnerException;
			while ( inner is not null )
			{
				detail += " / " + inner.Message;
				inner = inner.InnerException;
			}

			check.True( false, $"{name} threw: {detail}" );
		}
		finally
		{
			CircuitHost.Limits().Reset();
		}
	}

	// Every catalogue entry has a look, and every look's model is one the engine has.
	static void Table( CircuitCheck check )
	{
		var all = CircuitCatalog.All();
		check.True( all.Count >= 92, $"the catalogue lists its entries ({all.Count})" );

		foreach ( var entry in all )
		{
			var look = CircuitLooks.Find( entry.Id );
			check.True( look is not null, $"{entry.Id} has a look" );
			if ( look is null ) continue;

			check.True( !string.IsNullOrWhiteSpace( look.Name ), $"{entry.Id} has a name" );
			check.True( look.Size.x > 0 && look.Size.y > 0 && look.Size.z > 0, $"{entry.Id} has a size" );

			var model = look.Model();
			check.True( model is not null && !model.IsError, $"{entry.Id} model loads ({look.ModelPath})" );
			if ( model is null || model.IsError ) continue;

			check.True( model.Bounds.Size.x > 0 && model.Bounds.Size.y > 0 && model.Bounds.Size.z > 0, $"{entry.Id} model has a size" );
		}

		var screens = new[] { "display.text_screen", "display.console_screen", "display.digital_screen" };
		foreach ( var id in screens )
		{
			check.True( CircuitLooks.Find( id )?.Face != CircuitLookFace.None, $"{id} has a lit face" );
		}

		check.True( CircuitLooks.Find( "display.lamp" )?.Face == CircuitLookFace.None, "a lamp has no face (its light is the look)" );
		check.True( CircuitLooks.Find( "gate.and" )?.Face == CircuitLookFace.None, "a gate has no face" );
		check.True( CircuitLooks.Find( "nope.nope" ) is null, "an unknown id has no look" );
	}

	// The look places a part half its depth out of the surface, sized to its look on every axis.
	static void Placement( CircuitCheck check )
	{
		var surface = new Transform( new Vector3( 10, 20, 30 ), Rotation.LookAt( Vector3.Left ) );
		var look = CircuitLooks.Find( "display.text_screen" );
		var placed = CircuitLooks.Place( surface, look );
		var model = look.Model();

		check.Near( look.Size.y * 0.5f, surface.Position.Distance( placed.Position ), 0.01f, "it sits half its depth out of the surface" );
		var size = placed.Scale * model.Bounds.Size;
		check.Near( look.Size.x, size.y, 0.05f, "sized across the surface" );
		check.Near( look.Size.y, size.x, 0.05f, "sized out of the surface" );
		check.Near( look.Size.z, size.z, 0.05f, "sized up the surface" );
	}

	// A placed part of each family carries its look: its model, its tint, its size.
	static void Families( CircuitCheck check, CircuitTestRig rig )
	{
		var surface = new Transform( new Vector3( 0, 0, 100 ), Rotation.LookAt( Vector3.Up ) );
		var families = new[]
		{
			"gate.add", "input.button", "input.camera", "display.lamp", "display.text_screen",
			"display.sound_emitter", "sensor.gps", "physics.hoverball", "comms.radio", "comms.plug", "chip"
		};

		foreach ( var id in families )
		{
			var spawned = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = id, Surface = surface } );
			check.True( spawned.Ok, $"{id} spawns" );
			if ( !spawned.Ok ) continue;

			var go = rig.Keep( spawned.Object );
			var look = CircuitLooks.Find( id );
			var renderer = go.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
			check.True( renderer is not null && renderer.Model is not null, $"{id} has a model" );
			check.True( renderer is null || renderer.Model == look.Model(), $"{id} wears its own model" );
			check.True( renderer is null || renderer.Tint == look.Tint, $"{id} wears its colour" );

			var size = go.WorldScale * (renderer?.Model?.Bounds.Size ?? Vector3.Zero);
			check.Near( look.Size.x, size.y, 0.05f, $"{id} sized across" );
			check.Near( look.Size.y, size.x, 0.05f, $"{id} sized out" );
			check.Near( look.Size.z, size.z, 0.05f, $"{id} sized up" );
			check.True( go.Components.Get<BoxCollider>( FindMode.EverythingInSelf ) is not null, $"{id} has a collider" );
			check.True( go.Components.Get<Rigidbody>( FindMode.EverythingInSelf ) is not null, $"{id} has a body" );
		}

		// A lamp brings exactly one light (its glow); a gate brings none.
		var lamp = rig.Keep( CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = "display.lamp", Surface = surface } ).Object );
		check.Equal( 1, lamp.Components.GetAll<PointLight>( FindMode.EverythingInSelf ).Count(), "a lamp carries one light" );
		var gate = rig.Keep( CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = "gate.add", Surface = surface } ).Object );
		var steam = Connection.Local.SteamId.ToString();
		var hierarchyPrefix = steam.Length == 17 ? "[" + steam + "] " : "";
		check.Equal( hierarchyPrefix + "Lamp", lamp.Name, "hierarchy identifies the lamp owner and part" );
		check.Equal( hierarchyPrefix + "Add Gate", gate.Name, "hierarchy identifies the gate owner and operation" );
		check.Equal( 0, gate.Components.GetAll<PointLight>( FindMode.EverythingInSelf ).Count(), "a gate carries no light" );
	}

	// The ghost tint is the part's colour at the shared ghost strength.
	static void Ghost( CircuitCheck check )
	{
		var look = CircuitLooks.Find( "gate.and" );
		var valid = CircuitLooks.GhostTint( look, true );
		var invalid = CircuitLooks.GhostTint( look, false );
		check.Near( CircuitLook.GhostValid.a, valid.a, 0.001f, "a valid ghost is translucent" );
		check.Near( CircuitLook.GhostInvalid.a, invalid.a, 0.001f, "an invalid ghost is translucent" );
		check.True( valid.g > 0.1f, "the ghost keeps the part's colour" );
		check.True( invalid.g < valid.g, "an invalid ghost leans red" );
	}

	// A lamp placed by the spawner is dark until On, then lights.
	static void LampLight( CircuitCheck check, CircuitTestRig rig )
	{
		var surface = new Transform( new Vector3( 300, 0, 100 ), Rotation.LookAt( Vector3.Up ) );
		var lamp = (CircuitLamp)CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = "display.lamp", Surface = surface } ).Object
			.Components.Get<CircuitLamp>( FindMode.EverythingInSelf );
		var go = rig.Keep( lamp.GameObject );
		go.Enabled = true;

		var light = lamp.GameObject.Components.Get<PointLight>( FindMode.EverythingInSelf );
		check.True( light is not null && !light.Enabled, "a placed lamp starts dark" );
		lamp.Show();
		check.True( !lamp.Lit, "and shows unlit" );

		rig.Feed( lamp, "On", true );
		lamp.Show();
		check.True( lamp.Lit && light.Enabled, "On lights it" );
		lamp.Show();
		check.True( light.Enabled, "still lit on the next look" );

		rig.Feed( lamp, "On", false );
		lamp.Show();
		check.True( !light.Enabled, "off again is dark" );
	}

	// Names exist only near the local player, and come and go as the player moves.
	static void Panels( CircuitCheck check, CircuitTestRig rig )
	{
		var pool = CircuitLookPanels.Ensure( Game.ActiveScene );
		check.True( pool is not null, "the scene has a panel pool" );
		if ( pool is null ) return;

		var eye = Game.ActiveScene.Camera.WorldPosition;
		var gate = rig.Spawn( "gate.add", eye + Vector3.Forward * 200 );
		Refresh( pool );
		check.Equal( "Add", pool.TextFor( gate.GameObject ), "a near gate shows its name" );

		var lamp = rig.Spawn( "display.lamp", eye + Vector3.Forward * 220 );
		Refresh( pool );
		check.Equal( "Lamp", pool.TextFor( lamp.GameObject ), "a near lamp shows its name" );
		check.Equal( "Add", pool.TextFor( gate.GameObject ), "the gate keeps its panel" );

		// Away again: the panel hands back at once (freeing is by distance, not by visits).
		gate.GameObject.WorldPosition = eye + new Vector3( 4000, 0, 0 );
		Refresh( pool, 2 );
		check.True( pool.TextFor( gate.GameObject ) is null, "a gate beyond 12 metres has no panel" );
		check.Equal( "Lamp", pool.TextFor( lamp.GameObject ), "the near lamp keeps its panel" );

		// Back near: named again within a round-robin cycle.
		gate.GameObject.WorldPosition = eye + Vector3.Forward * 200;
		Refresh( pool );
		check.Equal( "Add", pool.TextFor( gate.GameObject ), "near again, named again" );
	}

	// A part placed far away has no panel until it is near (a late joiner's view).
	static void PanelsFar( CircuitCheck check, CircuitTestRig rig )
	{
		var pool = CircuitLookPanels.Ensure( Game.ActiveScene );
		var eye = Game.ActiveScene.Camera.WorldPosition;
		var far = rig.Spawn( "sensor.gps", eye + new Vector3( 0, 5000, 0 ) );
		Refresh( pool );
		check.True( pool.TextFor( far.GameObject ) is null, "a far sensor has no name panel" );

		far.GameObject.WorldPosition = eye + Vector3.Forward * 200;
		Refresh( pool );
		check.Equal( "GPS", pool.TextFor( far.GameObject ), "brought near, it is named" );
	}

	// Screens near the player show their content; the digital screen keeps its name (its pixels
	// are its face). The screens' send rate is off, so a change shows at once.
	static void Faces( CircuitCheck check, CircuitTestRig rig )
	{
		var pool = CircuitLookPanels.Ensure( Game.ActiveScene );
		var eye = Game.ActiveScene.Camera.WorldPosition;
		CircuitHost.Limits().ScreenUpdatesPerSecond = 0;

		var text = (CircuitTextScreen)rig.Spawn( "display.text_screen", eye + Vector3.Forward * 200 );
		Refresh( pool );
		check.Equal( "0", pool.TextFor( text.GameObject ), "an unwired text screen shows its Value input as a number" );

		rig.Feed( text, "Text", "hello world" );
		Refresh( pool );
		check.Equal( "hello world", pool.TextFor( text.GameObject ), "a text screen shows its text" );

		var console = (CircuitConsoleScreen)rig.Spawn( "display.console_screen", eye + Vector3.Forward * 210 );
		rig.Feed( console, "Text", "line one" );
		rig.Feed( console, "Write", true );
		Refresh( pool );
		check.Equal( "line one", pool.TextFor( console.GameObject ), "a console screen shows its line" );

		var digital = rig.Spawn( "display.digital_screen", eye + Vector3.Forward * 220 );
		Refresh( pool );
		check.Equal( "Digital Screen", pool.TextFor( digital.GameObject ), "a digital screen shows its name (its pixels are its face)" );

		text.GameObject.WorldPosition = eye + new Vector3( -4000, 0, 0 );
		Refresh( pool, 2 );
		check.True( pool.TextFor( text.GameObject ) is null, "a screen carried away stops showing" );
	}

	// The pool is finite: more near parts than panels still shows at most MaxPanels, and all
	// panels hand back once nothing is near.
	static void Pool( CircuitCheck check, CircuitTestRig rig )
	{
		CircuitHost.Limits().ScreenUpdatesPerSecond = 0;
		var pool = CircuitLookPanels.Ensure( Game.ActiveScene );
		var eye = Game.ActiveScene.Camera.WorldPosition;
		var made = new List<CircuitComponent>();
		var screen = (CircuitTextScreen)rig.Spawn( "display.text_screen", eye + Vector3.Forward * 175 );
		rig.Feed( screen, "Text", "live" );
		for ( var i = 0; i < CircuitLookPanels.MaxPanels + 8; i++ )
		{
			made.Add( rig.Spawn( "gate.add", eye + Vector3.Forward * 200 + Vector3.Right * (i * 2) ) );
		}

		Refresh( pool );
		check.True( pool.ShownCount <= CircuitLookPanels.MaxPanels, $"at most {CircuitLookPanels.MaxPanels} panels show ({pool.ShownCount})" );
		check.Equal( "live", pool.TextFor( screen.GameObject ), "ordinary labels cannot evict a live screen" );
		screen.GameObject.Enabled = false;
		var replacement = (CircuitTextScreen)rig.Spawn( "display.text_screen", eye + Vector3.Forward * 175 );
		rig.Feed( replacement, "Text", "replacement" );
		Refresh( pool );
		check.Equal( "replacement", pool.TextFor( replacement.GameObject ), "same-count registry replacement shows the new screen" );
		check.True( pool.TextFor( screen.GameObject ) is null, "the disabled screen gave back its panel" );

		// Carry everything this test file made away, so the pool empties.
		foreach ( var pair in CircuitWireRegistry.State().Objects )
		{
			if ( pair.Value.IsValid() ) pair.Value.WorldPosition = eye + new Vector3( 6000, 0, 0 );
		}

		Refresh( pool, 2 );
		check.Equal( 0, pool.ShownCount, "all panels hand back once nothing is near" );
	}

	static void PoolDistanceBand( CircuitCheck check, CircuitTestRig rig )
	{
		var pool = CircuitLookPanels.Ensure( Game.ActiveScene );
		var eye = Game.ActiveScene.Camera.WorldPosition;
		CircuitHost.Limits().ScreenUpdatesPerSecond = 0;
		var near = eye - Vector3.Right * 200f;
		const string text = "distance-band screen";
		const float holderRadius = 16f;
		var screen = (CircuitTextScreen)rig.Spawn( "display.text_screen", near );
		rig.Feed( screen, "Text", text );

		for ( var i = 0; i <= CircuitLookPanels.RefreshPerFrame; i++ )
			rig.Spawn( "gate.add", eye + Vector3.Forward * 6000f + Vector3.Right * (i * 32f) );

		check.True( CircuitWireRegistry.State().Objects.Count > CircuitLookPanels.RefreshPerFrame,
			"the registry needs more than one refresh to visit every part" );
		Refresh( pool );
		check.Equal( text, pool.TextFor( screen.GameObject ), "the screen shows its text at 200 units" );
		var holder = pool.GameObject.Children.FirstOrDefault( x => x.Enabled && x.WorldPosition.Distance( near ) < holderRadius );
		check.True( holder.IsValid(), "the nearby screen has an enabled panel holder" );
		if ( !holder.IsValid() ) return;

		var oldPosition = holder.WorldPosition;
		screen.GameObject.WorldPosition = eye - Vector3.Right * 525f;
		Refresh( pool );
		check.True( !holder.IsValid() || !holder.Enabled || holder.WorldPosition.Distance( oldPosition ) >= holderRadius,
			"moving the screen to 525 units leaves no enabled holder at its previous position" );

		screen.GameObject.WorldPosition = near;
		Refresh( pool );
		check.Equal( text, pool.TextFor( screen.GameObject ), "the screen text returns after re-entry and a full rotation" );
		check.True( pool.GameObject.Children.Any( x => x.Enabled && x.WorldPosition.Distance( near ) < holderRadius ),
			"an enabled holder is back at the nearby screen" );
	}

	// One full round-robin cycle plus a margin: a near part is visited and named however many
	// other parts this editor session still holds. (Freeing needs no cycle; it is by distance.)
	static int CycleRefreshes() => CircuitWireRegistry.State().Objects.Count / CircuitLookPanels.RefreshPerFrame + 3;

	static void Refresh( CircuitLookPanels pool ) => Refresh( pool, CycleRefreshes() );

	static void Refresh( CircuitLookPanels pool, int times )
	{
		for ( var i = 0; i < times; i++ ) pool.Refresh();
	}
}
