// Buildkit Play keeps Sandbox and the addon trees mounted.
// Play mounts test classes at startup. Never republish scripts during a running scene.
var root = @"__ROOT__";
var addons = "__ADDONS__".Split( ',', StringSplitOptions.RemoveEmptyEntries );
var filter = "__FILTER__";
var strictCrowd = "__SCALE__" == "64";
var scale = strictCrowd || "__SCALE__" == "1";
var report = new Dictionary<string, object>();



if ( !Game.IsPlaying ) return new { error = "Buildkit Play must be in play mode (tools/Test.ps1 starts it)." };

var originalScene = Game.ActiveScene;
var originalOwner = Connection.Local;
void ConfirmPlayScene( bool cleanup = false )
{
	if ( !cleanup ) cancellationToken.ThrowIfCancellationRequested();
	if ( !Game.IsEditor || !Game.IsPlaying || !originalScene.IsValid() || Game.ActiveScene != originalScene ||
		originalScene.Name != "testing_scene" || !Networking.IsHost || originalOwner == null ||
		Connection.Local != originalOwner || Connection.All.Count() != 1 )
		throw new Exception( "The original solo Buildkit Play session is no longer active." );
}
ConfirmPlayScene();

async System.Threading.Tasks.Task NextPlayFrame()
{
	ConfirmPlayScene();
	// A continuation can resume earlier in the same editor frame. Callers also
	// check Application.FrameCount before admitting the next fixture.
	var next = Game.Scripting.Run<System.Threading.Tasks.Task<int>>(
		"return Game.ActiveScene.GetAllComponents<BuildkitPlayMeter>().Single().NextFrame();" );
	await next.WaitAsync( System.TimeSpan.FromSeconds( 2 ), cancellationToken );
	ConfirmPlayScene();
}

// A physics fixture can throw the player into the air, where a later test finds them out of reach or in its way.
// Before each test they stand where they started again. Says how far off and how fast they were, or nothing.
var pawn = Game.Scripting.Run<GameObject>( "return Player.FindLocalPlayer()?.GameObject;" );
var home = pawn.IsValid() ? pawn.WorldPosition : default;
var moved = new List<string>();
string PutPlayerBack()
{
	if ( !pawn.IsValid() ) return null;
	var off = pawn.WorldPosition.Distance( home );
	if ( off < 1f ) return null;
	var body = pawn.GetComponent<PlayerController>()?.Body;
	var speed = body.IsValid() ? body.Velocity : Vector3.Zero;
	if ( body.IsValid() ) { body.Velocity = Vector3.Zero; body.AngularVelocity = Vector3.Zero; }
	pawn.WorldPosition = home;
	pawn.Transform.ClearInterpolation();
	return $"{off:0} units away, moving at {speed.Length:0} units a second ({speed:0})";
}

foreach ( var addon in addons )
{
	if ( report.Count > 0 )
	{
		// Destroy is deferred. In particular, Blueprint's 500x collider must retire
		// before the next suite starts making unfiltered physics queries.
		var boundary = Sandbox.Application.FrameCount;
		for ( var wait = 0; wait < 6 && Sandbox.Application.FrameCount - boundary < 2; wait++ )
			await NextPlayFrame();
		if ( Sandbox.Application.FrameCount - boundary < 2 )
			throw new Exception( "Play did not advance between addon suites." );
	}

	var path = System.IO.Path.Combine( root, addon, "Tests" );
	// A test that names server types is *Tests.server.csx, so a joining client is not sent it.
	var tests = System.IO.Directory.GetFiles( path, "*.csx", System.IO.SearchOption.AllDirectories )
		.Select( file => System.IO.Path.GetFileNameWithoutExtension( file ) )
		.Select( name => name.EndsWith( ".server" ) ? name.Substring( 0, name.Length - ".server".Length ) : name )
		.Where( name => name.EndsWith( "Tests" ) )
		.Where( name => (filter.Length == 0 || filter.Split( ',' ).Any( part => name.Contains( part.Trim() ) )) && (scale || !name.StartsWith( "BuildkitScale" )) );
	var results = new Dictionary<string, object>();
	// The inspector needs a stationary local player through several real input frames.
	// Run it on the fresh spawn before physics fixtures can throw the pawn out of reach.
	foreach ( var test in tests.OrderBy( t => t == "CircuitWireInspectorTests" ? 0 : 1 ).ThenBy( t => t ) )
	{
		// Never begin two fixtures on one frame. Keep timing gates inside the fixture.
		if ( results.Count > 0 && !test.StartsWith( "BuildkitScale" ) )
		{
			var prior = Sandbox.Application.FrameCount;
			for ( var wait = 0; wait < 6 && Sandbox.Application.FrameCount == prior; wait++ )
				await NextPlayFrame();
			if ( Sandbox.Application.FrameCount == prior )
				throw new Exception( "Play did not advance between tests." );
		}

		// The physics body follows on the next tick, so give it that before the test reads anything.
		var thrown = PutPlayerBack();
		if ( thrown is not null )
		{
			var line = $"the player after {addon}/{results.Keys.LastOrDefault() ?? "the start"}: {thrown}";
			moved.Add( line );
			Log.Info( "[buildkit test] PLAYER MOVED " + line );
			for ( var wait = 0; wait < 2; wait++ ) await NextPlayFrame();
		}

		string Measure( string body, bool cleanup = false )
		{
			ConfirmPlayScene( cleanup );
			var first = Sandbox.Application.FrameCount;
			var timer = System.Diagnostics.Stopwatch.StartNew();
			try { return Game.Scripting.Run<string>( body ); }
			finally
			{
				var ms = timer.Elapsed.TotalMilliseconds;
				if ( ms >= 8 )
					Log.Info( $"[buildkit test] {addon}/{test} frame={first} inclusive_ms={ms:0.000}" );
			}
		}

		try
		{
			if ( test.StartsWith( "BuildkitScale" ) )
			{
				// Destroy is deferred. Give the engine a full update to remove the previous
				// fixture before measuring scene queries and spawn listeners in this one.
				var startFrame = Sandbox.Application.FrameCount;
				for ( var wait = 0; wait < 6 && Sandbox.Application.FrameCount - startFrame < 2; wait++ )
					await NextPlayFrame();
				if ( Sandbox.Application.FrameCount - startFrame < 2 )
					throw new Exception( "The harness did not advance between fixtures." );

				// Inspect the play scene before the fixture takes its baseline. Include disabled
				// subtrees and rely on names because old scripts may already have unloaded.
				var holograms = 0;
				var fixtures = 0;
				foreach ( var go in Game.ActiveScene.GetAllObjects( false ) )
				{
					if ( !go.IsValid() || go.IsDestroyed ) continue;
					var name = go.Name ?? "";
					// Match only the host's "[17 ASCII digits] " prefix on Buildkit fixture names.
					if ( name.Length >= 23 && name[0] == '[' && name[18] == ']' && name[19] == ' ' &&
						name[20] == 'b' && name[21] == 'k' && name[22] == '_' )
					{
						var digit = 1;
						while ( digit < 18 && name[digit] >= '0' && name[digit] <= '9' ) digit++;
						if ( digit == 18 ) name = name.Substring( 20 );
					}
					if ( name == "circuit_chip_hologram" ) holograms++;
					else if ( name.StartsWith( "bk_crowd_" ) || name.StartsWith( "bk_scale_" ) ) fixtures++;
				}

				if ( holograms > 0 || fixtures > 0 )
				{
					results[test] = $"Fixture isolation failed before measurement. Found {holograms} inherited Circuit holograms and {fixtures} crowd/scale objects. Reset the Buildkit Play session before retrying.";
					continue;
				}
			}

			string failures;
			var budgetFixture = test == "CircuitBudgetTests";
			var inspectorFixture = test == "CircuitWireInspectorTests" || test == "BlueprintToolInputTests";
			var spacingFixture = test == "CircuitSpacingTests" || test == "CircuitWireHoverTests";
			// Both fixtures send real requests. Start outside prior tests' one-second spawn/edit window.
			if ( inspectorFixture || test == "CircuitPlacementIdentityTests" )
			{
				await System.Threading.Tasks.Task.Delay( 1050, cancellationToken );
				await NextPlayFrame();
			}
			if ( spacingFixture || inspectorFixture || budgetFixture || test == "AccessMappedDoorTests" || test == "CircuitWirePanelClickTests" || test == "CircuitChipPortEditTests" || test == "CircuitWheelTests" || test == "CircuitSelectorUiTests" || test == "SurfaceInputTests" || test == "StackToolInputTests" || test == "AlignToolInputTests" || test == "SignInputTests" || test == "BlueprintCopyTextTests" || test == "BuildkitPasteSafetyTests" )
			{
				var action = spacingFixture || inspectorFixture || budgetFixture || test == "CircuitSelectorUiTests" ? "Advance" : "Run";
				var setup = test == "CircuitSelectorUiTests" ? Measure( $"return {test}.Run();" ) : "";
				if ( !string.IsNullOrEmpty( setup ) )
				{
					results[test] = setup;
					continue;
				}
				failures = "WAIT";
				try
				{
					var frames = budgetFixture ? 1UL : 2UL;
					var attempts = inspectorFixture || test == "BuildkitPasteSafetyTests" ? 600 : 100;
					for ( var attempt = 0; attempt < attempts; attempt++ )
					{
						failures = Measure( $"return {test}.{action}();" );
						if ( failures != "WAIT" ) break;
						var frame = Sandbox.Application.FrameCount;
						for ( var wait = 0; wait < 6 && Sandbox.Application.FrameCount - frame < frames; wait++ )
							await NextPlayFrame();
						if ( Sandbox.Application.FrameCount - frame < frames )
							throw new Exception( $"{test} stalled between frames." );
					}
					if ( failures == "WAIT" ) failures = $"{test} exceeded {attempts} attempts.";
				}
				finally
				{
					Measure( $"{test}.Cleanup(); return \"\";", true );
				}
			}
			else if ( strictCrowd && test == "BuildkitScaleCrowdTests" )
				failures = Measure( "return BuildkitScaleCrowdTests.Run64();" );
			else failures = Measure( $"return {test}.Run();" );
			results[test] = string.IsNullOrEmpty( failures ) ? "pass" : failures;
		}
		catch ( Exception e )
		{
			ConfirmPlayScene();
			// The first frames say where it threw, which the owner otherwise has to probe for.
			var trace = e.ToString().Split( '\n' ).Select( x => x.Trim() ).Where( x => x.Length > 0 ).Take( 8 );
			results[test] = "threw: " + e.Message + " || " + string.Join( " | ", trace );
		}
	}
	report[addon] = results;
}

report["player moved"] = moved;
return report;
