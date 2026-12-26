/// <summary>
/// What parts look like: the look table covers every spawned part with an official model,
/// every standalone part gets its model, tint and size, the placement helpers agree
/// with the spawner, a lamp lights, and the pooled panels show live instrument and screen faces only near
/// the camera.
/// </summary>
public static class CircuitLookTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var limits = CircuitHost.Limits();
		var screenRate = limits.ScreenUpdatesPerSecond;
		try
		{
			Stage( check, "Table", () => Table( check ) );
			Stage( check, "Placement", () => Placement( check ) );
			Stage( check, "DoorHardware", () => DoorHardware( check ) );
			Stage( check, "DoorTrim", () => DoorTrim( check, rig ) );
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
			limits.ScreenUpdatesPerSecond = screenRate;
			rig.Dispose();
			if ( Game.ActiveScene.Camera.IsValid() ) CircuitLookPanels.Ensure( Game.ActiveScene ).Refresh();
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
	}

	// Every standalone part has a look, and every look uses an approved official asset.
	static void Table( CircuitCheck check )
	{
		var all = CircuitCatalog.All().Where( any => !any.IsExtension ).ToList();
		check.Equal( CircuitCatalog.Builtins().Count( any => CircuitGameItems.Allows( any.Id ) ), all.Count,
			"catalogue lists every built-in part the server allows" );

		foreach ( var entry in all )
		{
			var look = CircuitLooks.Find( entry.Id );
			if ( entry.Id == "control.fading_door" )
			{
				check.True( look is null && CircuitField.PathFor( entry.Id ) is null,
					"Fading Door preserves the target prop and has no separate body" );
				continue;
			}
			check.True( look is not null, $"{entry.Id} has a look" );
			if ( look is null ) continue;

			check.True( !string.IsNullOrWhiteSpace( look.Name ), $"{entry.Id} has a name" );
			check.True( look.Size.x > 0 && look.Size.y > 0 && look.Size.z > 0, $"{entry.Id} has a size" );

			var path = CircuitField.PathFor( entry.Id );
			check.True( look.Field && path == look.ModelPath && CircuitLooks.Available( entry.Id ),
				$"{entry.Id} resolves exactly to its mounted official field model ({path})" );

			var model = Model.Load( look.ModelPath );
			check.True( model is not null && !model.IsError, $"{entry.Id} exact model loads ({look.ModelPath})" );
			if ( model is null || model.IsError ) continue;

			check.True( look.Model() == model, $"{entry.Id} look resolves the exact asset" );
			var bounds = model.Bounds;
			check.True( CircuitPlacement.IsFinite( bounds.Center ), $"{entry.Id} model pivot is finite" );
			check.True( CircuitPlacement.IsFinite( bounds.Size ) && bounds.Size.x > 0 && bounds.Size.y > 0 && bounds.Size.z > 0,
				$"{entry.Id} model has finite positive dimensions" );
		}

		var screens = new[] { "display.text_screen", "display.console_screen", "display.digital_screen" };
		foreach ( var id in screens )
		{
			var look = CircuitLooks.Find( id );
			check.True( look is not null && look.Face != CircuitLookFace.None, $"{id} has a lit face" );
		}

		check.True( CircuitLooks.Find( "display.lamp" )?.Face == CircuitLookFace.None, "a lamp has no face (its light is the look)" );
		check.True( CircuitLooks.Find( "gate.and" )?.Face == CircuitLookFace.None, "a gate has no face" );
		check.True( CircuitLooks.Find( "nope.nope" ) is null, "an unknown id has no look" );
	}

	// Placement keeps the back of the model against the surface even with an offset pivot.
	static void Placement( CircuitCheck check )
	{
		var surface = new Transform( new Vector3( 10, 20, 30 ), new Angles( 27, 63, 11 ).ToRotation() );
		var look = CircuitLooks.Find( "display.text_screen" );
		if ( look is null ) return; // Table reports the missing mount.
		var model = look.Model();
		if ( model is null || model.IsError ) return;
		var placed = CircuitLooks.Place( surface, look );

		var rear = model.Bounds.Center - Vector3.Forward * (model.Bounds.Size.x * 0.5f);
		check.True( surface.Position.Distance( placed.PointToWorld( rear ) ) <= 0.01f, "model rear centre meets the surface" );
		check.Near( surface.Rotation.Forward, placed.Rotation.Forward, 0.001f, "placement faces outward" );
		check.Near( surface.Rotation.Up, placed.Rotation.Up, 0.001f, "placement keeps surface roll" );
		var size = placed.Scale * model.Bounds.Size;
		check.Near( look.Size.x, size.y, 0.05f, "sized across the surface" );
		check.Near( look.Size.y, size.x, 0.05f, "sized out of the surface" );
		check.Near( look.Size.z, size.z, 0.05f, "sized up the surface" );
	}

	static void DoorTrim( CircuitCheck check, CircuitTestRig rig )
	{
		var root = rig.Object( "trim", new Vector3( 0, 0, 7400 ) );
		root.WorldRotation = Rotation.FromYaw( 33f );
		var renderer = root.AddComponent<ModelRenderer>();
		foreach ( var path in new[] { "door_a/door_a", "door_b/door_b", "door_b/door_b2", "door_metal_a/door_metal_a", "door_metal_b/door_metal_b" } )
		{
			renderer.Model = Model.Load( "models/sbox/doors/" + path + ".vmdl" );
			var ribbed = path == "door_metal_a/door_metal_a";
			foreach ( var hardware in new[] { "key", "keypad", "smart" } )
			{
				var pose = CircuitDoorMount.Pose( root, hardware );
				var model = CircuitDoorMount.ModelFor( hardware );
				var outer = root.WorldTransform.PointToLocal( pose.PointToWorld( model.Bounds.Maxs ) );
				var label = path + " " + hardware;
				if ( path.StartsWith( "door_metal" ) )
					check.Near( .6f, (ribbed ? -1.35f : 0f) - outer.y, .01f, label + " outer clearance" );
				else
				{
					var trim = path == "door_a/door_a" ? 3.98f : 5.25f;
					var inner = root.WorldTransform.PointToLocal( pose.PointToWorld( new Vector3( 0, -model.Bounds.Maxs.y, 0 ) ) );
					check.Near( -outer.y, trim + inner.y, .01f, label + " equal side gaps" );
					check.True( -outer.y > .36f, label + " clears the moulding" );
				}
				if ( path == "door_a/door_a" )
				{
					check.Near( 3.24f, (outer.y - root.WorldTransform.PointToLocal( pose.Position ).y) * 2, .01f, label + " fits before moulding" );
					check.Near( 3f, root.WorldTransform.PointToLocal( pose.Position ).x, .01f, label + " trim contact" );
				}
				if ( !ribbed ) continue;
				check.Near( .6f, 51.7f - outer.z, .01f, label + " crossbar clearance" );
				check.Near( 2.65f, root.WorldTransform.PointToLocal( pose.Position ).x, .01f, label + " panel contact" );
			}
		}
	}

	static void DoorHardware( CircuitCheck check )
	{
		var pose = new Transform( new Vector3( 18, -24, 32 ), new Angles( 13, 56, 27 ).ToRotation() );
		CheckDoorHardware( check, "handle", new Vector3( 4f, 6.6f, 4.8f ), pose );
		CheckDoorHardware( check, "key", new Vector3( 4f, 6.6f, 8.1f ), pose );
		CheckDoorHardware( check, "smart", new Vector3( 4f, 7.1f, 9.8f ), pose );
		var keypad = CircuitDoorMount.PartModel( "keypad", 0 );
		var idleKeys = CircuitDoorMount.PartModel( "keypad", 1 );
		check.True( CircuitDoorMount.Parts( "keypad" ) == 2 && CircuitDoorMount.Available( "keypad" ) &&
			keypad is not null && !keypad.IsError && keypad.Name == "circuit/field/door_keypad.vmdl" &&
			idleKeys is not null && !idleKeys.IsError && idleKeys.Name == "circuit/field/key_idle.vmdl",
			"Door Keypad uses the authored housing and separate physical keys" );
		if ( keypad is null || keypad.IsError || idleKeys is null || idleKeys.IsError ) return;
		var housingPose = CircuitDoorMount.PartPose( pose, "keypad", keypad, 0 );
		var keysPose = CircuitDoorMount.PartPose( pose, "keypad", idleKeys, 1 );
		check.True( housingPose.Scale.x > 0 && housingPose.Position == pose.Position &&
			housingPose.Scale * new Vector3( 1f, .68f, .68f ) == keysPose.Scale && housingPose.Rotation == keysPose.Rotation,
			"Door Keypad keys follow the compact reader dimensions and rotation" );
		check.Near( new Vector3( 4f, 7.18f, 10.35f ), keypad.Bounds.Size, .01f, "integrated keypad envelope" );
		check.Near( pose.PointToWorld( new Vector3( .82f, 0, 5.15f ) ), keysPose.Position, .001f, "keys sit on reader above lever" );
	}

	static void CheckDoorHardware( CircuitCheck check, string id, Vector3 size, Transform pose )
	{
		var path = "circuit/field/door_" + id + ".vmdl";
		var model = CircuitDoorMount.PartModel( id, 0 );
		check.True( CircuitDoorMount.Parts( id ) == 1 && CircuitDoorMount.PartModel( id, 1 ) is null &&
			model is not null && !model.IsError && model.Name == path && model == CircuitDoorMount.ModelFor( id ),
			id + " uses the exact mounted hardware model" );
		if ( model is null || model.IsError ) return;

		var bounds = model.Bounds;
		check.Near( size, bounds.Size, 0.01f, id + " native hardware dimensions" );
		var rearCorner = new Vector3( -.6f, -4.8f, -1.8f );
		check.Near( rearCorner + size * .5f, bounds.Center, .01f, id + " authored pivot" );
		var placed = CircuitDoorMount.PartPose( pose, id, model, 0 );
		check.Near( pose.Position, placed.Position, 0.001f, id + " preserves mount origin" );
		check.Near( pose.Rotation.Forward, placed.Rotation.Forward, 0.001f, id + " local X follows mount normal" );
		check.Near( pose.Rotation.Up, placed.Rotation.Up, 0.001f, id + " keeps mount roll" );
		check.Near( pose.Scale, placed.Scale, 0.001f, id + " preserves mount scale" );
		var rear = bounds.Mins - rearCorner;
		check.Near( pose.Position, placed.PointToWorld( rear ), 0.01f, id + " mount plane stays aligned on a tilted surface" );
	}

	// Exercise every factory on an oblique mount. Keep the bodies disabled, as returned by Spawn.
	static void Families( CircuitCheck check, CircuitTestRig rig )
	{
		var surface = new Transform( new Vector3( -37, 23, 100 ), Rotation.From( 29, 51, -17 ) );
		foreach ( var entry in CircuitCatalog.All().Where( any => !any.IsExtension ).ToList() )
		{
			var id = entry.Id;
			if ( id == "control.fading_door" ) continue;
			var look = CircuitLooks.Find( id );
			if ( look is null ) continue; // Table reports the missing mount.
			var spawned = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = id, Surface = surface, TvScale = 1.5f } );
			var go = rig.Keep( spawned.Object );
			check.True( spawned.Ok && go.IsValid(), $"{id} spawns: {spawned.Reason}" );
			if ( !go.IsValid() ) continue;

			var renderer = go.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
			check.True( renderer.IsValid() && renderer.Model is not null && !renderer.Model.IsError &&
				renderer.Model == look.Model(), $"{id} wears the exact official model" );
			if ( !renderer.IsValid() || renderer.Model is null || renderer.Model.IsError ) continue;
			check.Equal( look.Tint, renderer.Tint, $"{id} keeps its authored tint" );

			var preview = CircuitTvSize.Place( surface, look, 1.5f );
			check.Near( preview.Position, go.WorldPosition, 0.001f, $"{id} preview position" );
			check.Near( preview.Scale, go.WorldScale, 0.001f, $"{id} preview scale" );
			check.Near( surface.Rotation.Forward, go.WorldRotation.Forward, 0.001f, $"{id} faces the mounting normal" );
			check.Near( surface.Rotation.Up, go.WorldRotation.Up, 0.001f, $"{id} keeps surface roll" );
			check.Near( preview.Rotation.Forward, go.WorldRotation.Forward, 0.001f, $"{id} preview facing" );
			check.Near( preview.Rotation.Up, go.WorldRotation.Up, 0.001f, $"{id} preview roll" );

			var envelope = look.Size * (CircuitTvSize.Screen( id ) ? 1.5f : 1f);
			if ( entry.IsGate )
			{
				check.Near( new Vector3( 10, 2.5f, 8 ), envelope, 0.001f, $"{id} gate face envelope" );
				var group = id.Replace( '.', '_' );
				check.Equal( group, renderer.MaterialGroup, $"{id} selects its operation marking" );
				check.True( renderer.Model.GetMaterialGroupIndex( group ) > 0, $"{id} marking exists in the loaded model" );
				for ( var district = 1; district <= 3; district++ )
				{
					var styled = CircuitLooks.Model( CircuitDistrict.Path( look.ModelPath, district ) );
					check.True( styled is not null && styled.GetMaterialGroupIndex( group ) > 0, $"{id} marking exists in district {district}" );
				}
			}
			if ( id == "chip" )
			{
				check.Equal( "circuit/field/chip.vmdl", look.ModelPath, "Chip uses its authored housing" );
				check.Near( new Vector3( 9, 1.75f, 6 ), envelope, 0.01f, "Chip face envelope" );
			}
			if ( id == "display.camera" )
				check.Equal( "circuit/field/cctv.vmdl", look.ModelPath, "camera uses the authored CCTV housing" );

			var box = go.Components.Get<BoxCollider>( FindMode.EverythingInSelf );
			check.True( box.IsValid(), $"{id} has a collider" );
			if ( box.IsValid() )
			{
				var halfDepth = Vector3.Forward * (box.Scale.x * 0.5f);
				check.Near( new Vector3( envelope.y, envelope.x, envelope.z ), box.Scale * go.WorldScale, 0.01f, $"{id} physical envelope" );
				check.Near( surface.Position, go.WorldTransform.PointToWorld( box.Center - halfDepth ), 0.01f, $"{id} collider rear centre meets the surface" );
				check.Near( surface.Position + surface.Rotation.Forward * envelope.y,
					go.WorldTransform.PointToWorld( box.Center + halfDepth ), 0.01f, $"{id} collider front centre" );
			}
			check.True( go.Components.Get<Rigidbody>( FindMode.EverythingInSelf ).IsValid(), $"{id} has a rigidbody" );
		}

		var lamp = rig.Keep( CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = "display.lamp", Surface = surface } ).Object );
		var gate = rig.Keep( CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = "gate.add", Surface = surface } ).Object );
		check.True( lamp.IsValid() && gate.IsValid(), "lamp and gate fixtures place" );
		if ( !lamp.IsValid() || !gate.IsValid() ) return;
		var steam = Connection.Local.SteamId.ToString();
		var hierarchyPrefix = steam.Length == 17 ? "[" + steam + "] " : "";
		check.Equal( hierarchyPrefix + "Lamp", lamp.Name, "hierarchy identifies the lamp owner and part" );
		check.Equal( hierarchyPrefix + "Add Gate", gate.Name, "hierarchy identifies the gate owner and operation" );
		check.Equal( 1, lamp.Components.GetAll<PointLight>( FindMode.EverythingInSelf ).Count(), "a lamp carries one light" );
		check.Equal( 0, gate.Components.GetAll<PointLight>( FindMode.EverythingInSelf ).Count(), "a gate carries no light" );
	}

	// The ghost tint is the part's colour at the shared ghost strength.
	static void Ghost( CircuitCheck check )
	{
		var look = CircuitLooks.Find( "gate.and" );
		if ( look is null ) return; // Table reports the missing mount.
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

	// Authored markers and lamps have no floating name. A live instrument does.
	static void Panels( CircuitCheck check, CircuitTestRig rig )
	{
		var pool = CircuitLookPanels.Ensure( Game.ActiveScene );
		var eye = Game.ActiveScene.Camera.WorldPosition;
		var gate = PlacePanelPart( check, rig, "gate.add", eye + Vector3.Forward * 200 );
		var lamp = PlacePanelPart( check, rig, "display.lamp", eye + Vector3.Forward * 220 );
		var instrument = PlacePanelPart( check, rig, "input.constant", eye + Vector3.Forward * 240 );
		if ( !gate.IsValid() || !lamp.IsValid() || !instrument.IsValid() ) return;
		var constant = (CircuitConstant)instrument;
		constant.Value = 42;
		constant.RunEvaluate();
		Refresh( pool );
		check.True( pool.TextFor( gate.GameObject ) is null && pool.TextFor( lamp.GameObject ) is null,
			"gate and lamp have no duplicate text panels even in range" );
		check.Equal( "42", pool.TextFor( constant.GameObject ), "the nearby instrument shows its real value" );

		var near = constant.WorldPosition;
		constant.GameObject.WorldPosition = eye + Vector3.Forward * 4000;
		pool.Refresh();
		check.True( pool.TextFor( constant.GameObject ) is null, "leaving range retires its readout immediately" );
		constant.GameObject.WorldPosition = near;
		Refresh( pool );
		check.Equal( "42", pool.TextFor( constant.GameObject ), "the readout returns on re-entry" );
	}

	static void PanelsFar( CircuitCheck check, CircuitTestRig rig )
	{
		var pool = CircuitLookPanels.Ensure( Game.ActiveScene );
		var eye = Game.ActiveScene.Camera.WorldPosition;
		var part = PlacePanelPart( check, rig, "sensor.gps", eye + Vector3.Right * 5000 );
		if ( part is not CircuitGps far ) return;
		Refresh( pool );
		check.True( pool.TextFor( far.GameObject ) is null, "a far sensor has no panel" );

		var near = eye + Vector3.Forward * 200;
		far.GameObject.WorldPosition = near;
		far.RunThink( 0.2f );
		Refresh( pool );
		var position = far.WorldPosition;
		check.Equal( $"{position.x:0}  {position.y:0}  {position.z:0}", pool.TextFor( far.GameObject ), "brought near, the GPS displays its position" );
	}

	static void Faces( CircuitCheck check, CircuitTestRig rig )
	{
		var pool = CircuitLookPanels.Ensure( Game.ActiveScene );
		var eye = Game.ActiveScene.Camera.WorldPosition;
		CircuitHost.Limits().ScreenUpdatesPerSecond = 0;

		var text = PlacePanelPart( check, rig, "display.text_screen", eye + Vector3.Forward * 200 ) as CircuitTextScreen;
		var console = PlacePanelPart( check, rig, "display.console_screen", eye + Vector3.Forward * 210 ) as CircuitConsoleScreen;
		var digital = PlacePanelPart( check, rig, "display.digital_screen", eye + Vector3.Forward * 220 );
		if ( !text.IsValid() || !console.IsValid() || !digital.IsValid() ) return;
		Refresh( pool );
		check.Equal( "0", pool.TextFor( text.GameObject ), "an unwired text screen shows its Value input as a number" );

		rig.Feed( text, "Text", "hello world" );
		Refresh( pool );
		check.Equal( "hello world", pool.TextFor( text.GameObject ), "a text screen shows its text" );
		rig.Feed( console, "Text", "line one" );
		rig.Feed( console, "Write", true );
		Refresh( pool );
		check.Equal( "line one", pool.TextFor( console.GameObject ), "a console screen shows its line" );
		check.True( pool.TextFor( digital.GameObject ) is null, "Digital shows its pixels without a floating name" );

		text.GameObject.WorldPosition = eye + new Vector3( -4000, 0, 0 );
		pool.Refresh();
		check.True( pool.TextFor( text.GameObject ) is null, "a screen carried away stops showing" );
	}

	// Exceed the fixed pool with actual instrument readouts and protect the screen slot.
	static void Pool( CircuitCheck check, CircuitTestRig rig )
	{
		CircuitHost.Limits().ScreenUpdatesPerSecond = 0;
		var pool = CircuitLookPanels.Ensure( Game.ActiveScene );
		var eye = Game.ActiveScene.Camera.WorldPosition;
		var screen = PlacePanelPart( check, rig, "display.text_screen", eye + Vector3.Forward * 175 ) as CircuitTextScreen;
		if ( !screen.IsValid() ) return;
		rig.Feed( screen, "Text", "live" );
		Refresh( pool );

		var made = new List<CircuitComponent>();
		for ( var i = 0; i < CircuitLookPanels.MaxPanels + 8; i++ )
		{
			var part = PlacePanelPart( check, rig, "input.constant", eye + Vector3.Forward * 200 + Vector3.Right * (i * 2) );
			if ( part is not CircuitConstant instrument ) continue;
			instrument.Value = i + 1;
			instrument.RunEvaluate();
			made.Add( instrument );
		}
		Refresh( pool );
		var shown = made.Count( part => pool.TextFor( part.GameObject ) is not null );
		check.True( made.Count > CircuitLookPanels.MaxPanels && shown > 0 && shown < made.Count &&
			pool.ShownCount <= CircuitLookPanels.MaxPanels, "live instrument pressure reaches the bounded panel pool" );
		check.Equal( "live", pool.TextFor( screen.GameObject ), "ordinary instruments cannot evict a live screen" );

		screen.GameObject.Enabled = false;
		var replacement = PlacePanelPart( check, rig, "display.text_screen", eye + Vector3.Forward * 175 ) as CircuitTextScreen;
		if ( !replacement.IsValid() ) return;
		rig.Feed( replacement, "Text", "replacement" );
		Refresh( pool );
		check.Equal( "replacement", pool.TextFor( replacement.GameObject ), "same-count registry replacement shows the new screen" );
		check.True( pool.TextFor( screen.GameObject ) is null, "the disabled screen gave back its panel" );

		made.Add( replacement );
		foreach ( var part in made )
			part.GameObject.WorldPosition = eye + Vector3.Forward * 6000;
		pool.Refresh();
		check.True( made.All( part => pool.TextFor( part.GameObject ) is null ), "all fixture panels retire out of range" );
	}

	static void PoolDistanceBand( CircuitCheck check, CircuitTestRig rig )
	{
		var pool = CircuitLookPanels.Ensure( Game.ActiveScene );
		var eye = Game.ActiveScene.Camera.WorldPosition;
		CircuitHost.Limits().ScreenUpdatesPerSecond = 0;
		var near = eye - Vector3.Right * 200f;
		const string text = "distance-band screen";
		const float holderRadius = 16f;
		var screen = PlacePanelPart( check, rig, "display.text_screen", near ) as CircuitTextScreen;
		if ( !screen.IsValid() ) return;
		rig.Feed( screen, "Text", text );

		// These deliberately unrendered gates only occupy registry visits, never panel slots.
		for ( var i = 0; i <= CircuitLookPanels.RefreshPerFrame; i++ )
			rig.Spawn( "gate.add", eye + Vector3.Forward * 6000f + Vector3.Right * (i * 32f) );

		check.True( CircuitWireRegistry.State().Objects.Count > CircuitLookPanels.RefreshPerFrame,
			"the registry needs more than one refresh to visit every part" );
		Refresh( pool );
		check.Equal( text, pool.TextFor( screen.GameObject ), "the screen shows its text at 200 units" );
		var holder = pool.GameObject.Children.FirstOrDefault( x => x.Enabled && x.WorldPosition.Distance( near ) < holderRadius &&
			x.GetComponent<TextRenderer>()?.TextScope.Text == text );
		check.True( holder.IsValid(), "the nearby screen has an enabled panel holder" );
		if ( !holder.IsValid() ) return;

		var oldPosition = holder.WorldPosition;
		screen.GameObject.WorldPosition = eye - Vector3.Right * 525f;
		pool.Refresh();
		check.True( !holder.IsValid() || !holder.Enabled || holder.WorldPosition.Distance( oldPosition ) >= holderRadius,
			"moving the screen to 525 units leaves no enabled holder at its previous position" );

		screen.GameObject.WorldPosition = near;
		Refresh( pool );
		check.Equal( text, pool.TextFor( screen.GameObject ), "the screen text returns after re-entry and a full rotation" );
		check.True( pool.GameObject.Children.Any( x => x.Enabled && x.WorldPosition.Distance( near ) < holderRadius &&
			x.GetComponent<TextRenderer>()?.TextScope.Text == text ), "the same readout is back at the nearby screen" );
	}

	static CircuitComponent PlacePanelPart( CircuitCheck check, CircuitTestRig rig, string id, Vector3 position )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = id, Surface = new Transform( position, Rotation.Identity )
		} );
		var root = rig.Keep( result.Object );
		check.True( result.Ok && root.IsValid(), id + " places for the panel test: " + result.Reason );
		if ( !root.IsValid() ) return null;
		root.Enabled = true;
		return root.GetComponent<CircuitComponent>();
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
