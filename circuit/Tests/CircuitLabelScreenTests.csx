/// <summary>Every placed part near the camera carries a name board; long names run across it.</summary>
public static class CircuitLabelScreenTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		var camera = scene?.Camera;
		if ( !camera.IsValid() ) return "A playing camera is required";
		var screens = CircuitLabelScreens.Ensure( scene );
		if ( !screens.IsValid() ) return "The label pool was not made";

		var rig = new CircuitTestRig();
		try
		{
			var view = camera.WorldRotation;
			var center = camera.WorldPosition + view.Forward * 80f;
			var face = Rotation.LookAt( -view.Forward, view.Up );
			var ids = new[] { "input.button", "gate.and", "sensor.ranger", "physics.servo" };
			var parts = new List<GameObject>();
			for ( var i = 0; i < ids.Length; i++ )
			{
				var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
				{
					Caller = Connection.Local, Entry = ids[i], Surface = new Transform( center + view.Right * (i - 2) * 16f, face )
				} );
				check.True( result.Ok && result.Object.IsValid(), "spawn " + ids[i] );
				if ( !result.Object.IsValid() ) return check.Result();
				parts.Add( rig.Keep( result.Object ) );
				result.Object.Enabled = true;
			}

			foreach ( var go in parts )
			{
				var placed = go.GetComponent<CircuitComponent>();
				check.True( placed.WireLabel == "" && placed.TagColor.a <= 0, "placing writes no tag: " + placed.CatalogId );
			}
			// The fading door is the player's own prop: it has no casing to carry a plate.
			foreach ( var entry in CircuitCatalog.All().Where( x => x.Id != "control.fading_door" ) )
				check.True( !string.IsNullOrWhiteSpace( CircuitLooks.Metadata( entry.Id )?.Name ), entry.Id + " has a default name" );
			check.Equal( "", CircuitComponent.CleanLabel( "   " ), "spaces are no tag" );
			check.Equal( "", CircuitComponent.CleanLabel( " \u200b\u2060\u00ad " ), "invisible characters are no tag" );
			var tagDraft = CircuitCatalogSheet.LiveDraft( parts[1].GetComponent<CircuitComponent>() );
			var unset = new CircuitTagDraft { Values = new CircuitDraftValues( tagDraft ) };
			unset.TagColor = unset.TagColor;
			var kept = System.Text.Json.Nodes.JsonNode.Parse( tagDraft.Settings )["TagColor"];
			check.True( Json.FromNode<Color>( kept ).a <= 0, "showing the district colour does not choose it" );

			screens.Refresh();
			for ( var i = 0; i < ids.Length; i++ )
			{
				var name = CircuitLooks.Metadata( ids[i] ).Name;
				check.Equal( name, screens.TextFor( parts[i] ), ids[i] + " board names the part" );
				var board = screens.BoardFor( parts[i] );
				check.True( board.IsValid() && board.Enabled, ids[i] + " has a physical board" );
				if ( board.IsValid() ) check.True( board.WorldPosition.Distance( parts[i].WorldPosition ) < 20f, ids[i] + " board is on the part" );
			}
			check.Equal( "And", screens.WindowFor( parts[1] ), "a short name stands still and whole" );

			// Long names shrink to fit the plate; only a very long typed one still scrolls.
			var plate = new Vector2( 3.2f, 1f );
			var names = CircuitCatalog.All().Where( x => x.Id != "control.fading_door" ).Select( x => CircuitLooks.Metadata( x.Id )?.Name )
				.Concat( new[] { "Key lock", "Keypad", "Smart lock" } );
			foreach ( var builtIn in names )
				check.True( CircuitLabelScreens.ShowsWhole( builtIn, plate ), "shows whole: " + builtIn );
			var full = CircuitLabelScreens.FittedScale( "And", plate );
			check.True( CircuitLabelScreens.FittedScale( "Vector Thruster", plate ) < full, "a long name is drawn smaller" );
			check.Near( full, CircuitLabelScreens.FittedScale( "Gate", plate ), 0.0001f, "a short name keeps full size" );
			check.True( !CircuitLabelScreens.ShowsWhole( "North warehouse loading bay door override", plate ), "a very long name still scrolls" );

			const string long_ = "North warehouse loading bay door override";
			var servo = parts[3].GetComponent<CircuitComponent>();
			servo.WireLabel = long_;
			screens.Refresh();
			check.Equal( long_, screens.TextFor( parts[3] ), "a Wire label replaces the type name" );
			var window = screens.WindowFor( parts[3] );
			check.True( window is not null && window.Length < long_.Length, "a long name is windowed: " + window );

			var size = window?.Length ?? 8;
			var seen = new HashSet<int>();
			var loop = long_ + "   ";
			for ( var step = 0; step < loop.Length; step++ )
			{
				var slice = CircuitLabelScreens.Ticker( long_, size, (step + 0.5f) / CircuitLabelScreens.ScrollSpeed );
				check.Equal( size, slice.Length, "the ticker keeps its width" );
				seen.Add( step );
				check.Equal( loop[step], slice[0], "the ticker reaches character " + step );
			}
			check.Equal( loop.Length, seen.Count, "no character is cut off" );

			// The name sits in the casing's recess, just proud of its face, with no drawn backing.
			var buttonBoard = screens.BoardFor( parts[0] );
			var recess = CircuitLabelScreens.Plate( parts[0].GetComponent<ModelRenderer>().Model.Name );
			var words = buttonBoard.Children.First( x => x.GetComponent<TextRenderer>() is not null );
			var depth = parts[0].WorldTransform.PointToLocal( words.WorldPosition ).x;
			check.True( depth > recess[0] && depth < recess[0] + 0.2f, "the name is on the recessed face: " + depth );
			check.Equal( 1, buttonBoard.Children.Count( x => x.Enabled && x.GetComponent<ModelRenderer>() is not null ), "only the tag strip is drawn" );
			check.Equal( "Label tag colour", CircuitSheetPhrase.Resolve( "#circuit.setting.tag_color" ), "the tag row has a caption" );

			// The tag strip starts in the district's accent and takes the player's colour from the Wire setting.
			Color Strip() => screens.BoardFor( parts[0] ).Children
				.Select( x => x.GetComponent<ModelRenderer>() ).Where( x => x is not null ).Last().Tint;
			check.Equal( CircuitLabelScreens.AccentColour( 0 ), Strip(), "an untagged part keeps its district's accent" );
			var button = parts[0].GetComponent<CircuitComponent>();
			var draft = CircuitCatalogSheet.LiveDraft( button );
			var fields = new CircuitTagDraft { Values = new CircuitDraftValues( draft ) };
			fields.TagColor = Color.Red;
			var patch = new System.Text.Json.Nodes.JsonObject();
			patch["TagColor"] = Json.ToNode( Color.Red );
			check.True( CircuitWireSettings.Accepts( button, patch.ToJsonString() ), "Wire accepts a tag colour" );
			button.TagColor = Color.Red;
			screens.Refresh();
			check.Equal( Color.Red, Strip(), "the strip takes the tag colour" );
			var gate = parts[1].GetComponent<CircuitComponent>();
			check.True( CircuitCatalogSheet.LiveDraft( gate ).Settings.Contains( "TagColor" ), "a gate offers the tag colour" );

			// A wheel turns under its board instead of carrying it round. It stands level, wherever the player looks:
			// the tag keeps the wheel's own heading, so a wheel tipped toward a pitched view would tip its tag too.
			var level = Rotation.LookAt( -view.Forward.WithZ( 0 ).Normal, Vector3.Up );
			var wheel = CircuitSpawner.Spawn( new CircuitSpawnRequest
			{
				Caller = Connection.Local, Entry = "physics.wheel", Surface = new Transform( center - view.Right * 48f, level )
			} );
			check.True( wheel.Ok && wheel.Object.IsValid(), "spawn physics.wheel" );
			if ( wheel.Object.IsValid() )
			{
				var tyre = rig.Keep( wheel.Object );
				tyre.Enabled = true;
				tyre.WorldRotation *= Rotation.FromRoll( 180f );
				screens.Refresh();
				var sign = screens.BoardFor( tyre );
				check.True( sign.IsValid() && sign.WorldRotation.Up.z > 0.9f, "a turned wheel keeps its tag upright in the hub" );
			}

			// A door's board rides its fitting, not the leaf.
			var doorRoot = rig.Object( "label_door_fixture", center + view.Right * 40f );
			doorRoot.WorldRotation = face;
			doorRoot.AddComponent<BoxCollider>().Scale = new Vector3( 4, 56, 96 );
			var door = doorRoot.AddComponent<CircuitDoorDevice>();
			door.Configure( "keypad" );
			check.True( CircuitDoorHardware.Update( door, "keypad" ) is not null, "the door has fittings" );
			screens.Refresh();
			check.Equal( "Keypad", screens.TextFor( doorRoot ), "the fitting is labelled" );
			var doorDraft = CircuitCatalogSheet.LiveDraft( door );
			check.True( doorDraft is not null && CircuitCatalogSheet.HasLiveFields( doorDraft ), "a door offers the tag colour" );
			var doorPatch = new System.Text.Json.Nodes.JsonObject();
			doorPatch["TagColor"] = Json.ToNode( Color.Green );
			check.True( CircuitWireSettings.TagDoor( door, doorPatch.ToJsonString() ), "Wire tags a door" );
			check.Equal( Color.Green, door.TagColor, "the door keeps its tag colour" );
			var doorBoard = screens.BoardFor( doorRoot );
			var fitting = CircuitDoorHardware.Fitting( door, false );
			check.True( doorBoard.IsValid() && fitting.IsValid() && doorBoard.WorldPosition.Distance( fitting.WorldPosition ) < 6f, "the board is by the fitting" );

			// A pick in play takes several frames and ends with the same boards.
			var shown = screens.ShownCount;
			screens.Begin();
			var frames = 0;
			while ( screens.Step( 2, 2, 2 ) && frames < 1000 ) frames++;
			check.True( frames > 3 && frames < 1000, "the pick is spread over frames: " + frames );
			check.Equal( shown, screens.ShownCount, "a spread pick keeps the same boards" );

			parts[0].WorldPosition = camera.WorldPosition + view.Forward * (CircuitLabelScreens.Distance + 100f);
			screens.Refresh();
			check.Equal( null, screens.TextFor( parts[0] ), "a far part has no board" );

			// No modelled nameplate, no tag: nothing is drawn beside or above such a part.
			parts[1].GetComponent<ModelRenderer>().Model = Model.Load( "models/dev/box.vmdl" );
			screens.Refresh();
			check.Equal( null, screens.TextFor( parts[1] ), "a part without a nameplate shows no tag" );
			check.True( CircuitLabelScreens.PlateFor( parts[1].GetComponent<CircuitComponent>(), Model.Load( "models/dev/box.vmdl" ) ) is null, "and states none" );

			// Every part in every district, and every door fitting, has its tag inside its own casing.
			foreach ( var entry in CircuitCatalog.All().Where( x => !x.IsExtension && x.Id != "control.fading_door" ) )
				for ( var district = 0; district <= 3; district++ )
					SetIn( check, CircuitLooks.Find( entry.Id, district )?.Model(), entry.Id + " district " + district );
			foreach ( var hardware in new[] { "key", "keypad", "smart" } )
				for ( var district = 0; district <= 3; district++ )
				{
					SetIn( check, CircuitDoorMount.ModelFor( hardware, district ), hardware + " district " + district );
					SetIn( check, CircuitDoorMount.ModelFor( hardware, district, true ), hardware + " reverse district " + district );
				}

			parts[1].Destroy();
			screens.Refresh();
			check.True( screens.ShownCount <= CircuitLabelScreens.MaxLabels, "the pool is bounded" );
		}
		finally
		{
			rig.Dispose();
			screens.Refresh();
		}
		return check.Result();
	}

	static void SetIn( CircuitCheck check, Model model, string label )
	{
		var plate = model is null || model.IsError ? null : CircuitLabelScreens.Plate( model.Name );
		if ( plate is null ) { check.True( false, label + " has no nameplate" ); return; }
		var low = model.Bounds.Mins - new Vector3( 0.1f, 0.1f, 0.1f );
		var high = model.Bounds.Maxs + new Vector3( 0.1f, 0.1f, 0.1f );
		check.True( plate[0] >= low.x && plate[0] <= high.x && plate[1] - plate[3] * 0.5f >= low.y && plate[1] + plate[3] * 0.5f <= high.y &&
			plate[2] - plate[4] * 0.5f >= low.z && plate[2] + plate[4] * 0.5f <= high.z, label + " tag is inside the casing" );
	}
}
