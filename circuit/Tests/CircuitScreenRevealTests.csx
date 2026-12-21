/// <summary>Check physical screen visibility through the real panel pool at refresh boundaries.</summary>
public static class CircuitScreenRevealTests
{
	const string Prefix = "CM reveal fixture ";

	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		var camera = scene?.Camera;
		if ( !camera.IsValid() ) return "screen reveal requires the test scene camera";
		var model = CircuitLooks.Find( "display.text_screen" )?.Model();
		if ( model is null || model.IsError ) return "screen reveal requires the current screen housing model";
		var constantLook = CircuitLooks.Find( "input.constant" );
		var constantModel = constantLook?.Model();
		if ( constantModel is null || constantModel.IsError ) return "screen reveal requires the current Constant housing model";
		var pool = CircuitLookPanels.Ensure( scene );
		var roots = new List<GameObject>();
		try
		{
			pool.Refresh();
			var at = camera.WorldPosition + camera.WorldRotation.Forward * 96f;
			var facing = Rotation.LookAt( -camera.WorldRotation.Forward, camera.WorldRotation.Up );
			var screen = Spawn( roots, model, at, facing, Prefix + "initial" );
			var constantRoot = Body( roots, constantModel, at + camera.WorldRotation.Right * 40f, facing );
			var constant = constantRoot.AddComponent<CircuitConstant>();
			constant.CatalogId = "input.constant";
			constant.Value = 19;
			constant.RunEvaluate();
			pool.Refresh();
			check.Equal( 0, Visible( pool ).Count, "first physical presentation leaves the ink hidden" );
			check.True( pool.TextFor( constantRoot ) is null, "first physical Constant presentation leaves the label hidden" );

			screen.Shown = Prefix + "before reveal";
			constant.Value = 27;
			constant.RunEvaluate();
			RefreshCycle( pool );
			var visible = Visible( pool );
			check.Equal( 1, visible.Count, "one registry traversal reveals one screen label" );
			var label = visible.FirstOrDefault();
			check.Equal( screen.Shown, label?.TextScope.Text, "revealed label uses the value published after activation" );
			check.Equal( constantLook.Field ? "27" : constantLook.Name, pool.TextFor( constantRoot ),
				"reveal shows the current Constant presentation" );
			constantRoot.Enabled = false;
			screen.Shown = Prefix + "updated";
			RefreshCycle( pool );
			visible = Visible( pool );
			check.True( label.IsValid() && visible.Count == 1 && visible[0] == label &&
				label.TextScope.Text == screen.Shown, "one registry traversal updates the same visible label" );

			var screens = new List<CircuitTextScreen> { screen };
			for ( var i = 0; i < CircuitLookPanels.MaxPanels; i++ )
			{
				var position = at + camera.WorldRotation.Right * ((i % 8 - 4) * 16f) +
					camera.WorldRotation.Up * ((i / 8 + 1) * 15f);
				screens.Add( Spawn( roots, model, position, facing, Prefix + i ) );
			}
			pool.Refresh();
			for ( var pass = 0; pass < 3; pass++ )
			{
				for ( var i = 0; i < screens.Count; i++ ) screens[i].Shown = $"{Prefix}{pass}/{i}";
				RefreshCycle( pool );
				visible = Visible( pool );
				check.Equal( CircuitLookPanels.MaxPanels, visible.Count, "full pool reveals without repeated delays on pass " + pass );
				check.Equal( CircuitLookPanels.MaxPanels, pool.ShownCount, "pool remains at its slot cap on pass " + pass );
				var rendered = visible.Select( item => item.TextScope.Text ).ToList();
				check.Equal( rendered.Count, rendered.Distinct().Count(), "no duplicate or stale screen text on pass " + pass );
				check.True( rendered.All( text => screens.Any( candidate => candidate.Shown == text ) ),
					"each reused slot shows a current value on pass " + pass );
			}
		}
		finally
		{
			foreach ( var root in roots )
			{
				if ( !root.IsValid() ) continue;
				root.Enabled = false;
				root.Destroy();
			}
			pool.Refresh();
		}
		check.Equal( 0, Visible( pool ).Count, "disposed fixture leaves no active ink" );
		return check.Result();
	}

	static void RefreshCycle( CircuitLookPanels pool )
	{
		// Count the same valid registrations as the pool, including roots awaiting end-of-frame teardown.
		var count = CircuitWireRegistry.State().Objects.Values.Count( root => root.IsValid() );
		var slice = CircuitLookPanels.RefreshPerFrame;
		var refreshes = Math.Max( 1, (count + slice - 1) / slice );
		for ( var i = 0; i < refreshes; i++ ) pool.Refresh();
	}

	static CircuitTextScreen Spawn( List<GameObject> roots, Model model, Vector3 at, Rotation facing, string content )
	{
		var root = Body( roots, model, at, facing );
		var screen = root.AddComponent<CircuitTextScreen>();
		screen.CatalogId = "display.text_screen";
		screen.Shown = content;
		return screen;
	}

	static GameObject Body( List<GameObject> roots, Model model, Vector3 at, Rotation facing )
	{
		var root = new GameObject( true, "circuit_test_screen_reveal" );
		roots.Add( root );
		root.WorldTransform = new Transform( at, facing );
		root.AddComponent<ModelRenderer>().Model = model;
		return root;
	}

	static List<TextRenderer> Visible( CircuitLookPanels pool ) => pool.GameObject.Children
		.Select( child => child.GetComponent<TextRenderer>( true ) )
		.Where( label => label.IsValid() && label.Active && label.TextScope.Text?.StartsWith( Prefix ) == true ).ToList();
}
