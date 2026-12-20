// Body for sbox-cli run_csharp, used by tools/Test.ps1 through tools/Harness.ps1.
// __ROOT__ is the repo root, __ADDONS__ a comma-separated list of addon folders and __FILTER__
// an optional test class name filter (substring, empty for all).
//
// Runs in the harness editor while it is in play mode, so the scene has a host, a player and
// Sandbox's systems. For each addon it loads the addon's scripts and its Tests/*.csx, then calls
// every test class: a file Tests/<Name>.csx declares `public static class <Name>` with
// `public static string Run()`, which returns "" when every check passed, or the failures.
// Scripts are removed afterwards, but scene objects can survive a failed run. As in
// CompileScripts.cs, loading and unloading are one LoadFiles call each, together with Sandbox's
// own scripts (__SANDBOX__), because every publication leaves an assembly behind.

var root = @"__ROOT__";
var addons = "__ADDONS__".Split( ',', StringSplitOptions.RemoveEmptyEntries );
var filter = "__FILTER__";
var scale = "__SCALE__" == "1";
var report = new Dictionary<string, object>();

var sandbox = new Dictionary<string, string>();
foreach ( var file in System.IO.Directory.GetFiles( @"__SANDBOX__", "*.csx", System.IO.SearchOption.AllDirectories ) )
	sandbox[System.IO.Path.GetRelativePath( @"__SANDBOX__", file ).Replace( '\\', '/' ).ToLowerInvariant()] = await System.IO.File.ReadAllTextAsync( file, cancellationToken );

if ( !Game.IsPlaying ) return new { error = "The harness editor must be in play mode (tools/Test.ps1 starts it)." };

foreach ( var addon in addons )
{
	var files = new Dictionary<string, string>( sandbox );
	var tests = new List<string>();

	// "integration" is not an addon: it loads all four addons together with integration/Tests.
	var folders = addon == "integration"
		? new[] { "circuit/Assets", "blueprint/Assets", "stack/Assets", "align/Assets", "integration/Tests" }
		: new[] { addon + "/Assets", addon + "/Tests" };
	foreach ( var folder in folders )
	{
		var path = System.IO.Path.Combine( root, folder );
		if ( !System.IO.Directory.Exists( path ) ) continue;

		foreach ( var file in System.IO.Directory.GetFiles( path, "*.csx", System.IO.SearchOption.AllDirectories ) )
		{
			var name = "buildkit_test/" + addon + "/" + System.IO.Path.GetRelativePath( root, file ).Replace( '\\', '/' );
			files[name] = await System.IO.File.ReadAllTextAsync( file, cancellationToken );

			var className = System.IO.Path.GetFileNameWithoutExtension( file );
			if ( folder.EndsWith( "Tests" ) && className.EndsWith( "Tests" ) && (filter.Length == 0 || className.Contains( filter )) && (scale || !className.StartsWith( "BuildkitScale" )) )
				tests.Add( className );
		}
	}

	var problems = Game.Scripting.LoadFiles( files ).Diagnostics.Select( d => d.ToString() ).Distinct().ToList();

	var results = new Dictionary<string, object>();
	if ( problems.Count > 0 )
	{
		results["compile"] = problems;
	}
	else
	{
		foreach ( var test in tests.OrderBy( t => t ) )
		{
			try
			{
				if ( test.StartsWith( "BuildkitScale" ) )
				{
					// Destroy is deferred. Give the engine a full update to remove the previous
					// fixture before measuring scene queries and spawn listeners in this one.
					var startFrame = Sandbox.Application.FrameCount;
					for ( var wait = 0; wait < 200 && Sandbox.Application.FrameCount - startFrame < 2; wait++ )
						await System.Threading.Tasks.Task.Delay( 10, cancellationToken );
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
						results[test] = $"Fixture isolation failed before measurement. Found {holograms} inherited Circuit holograms and {fixtures} crowd/scale objects. Reset the dedicated harness play session before retrying.";
						continue;
					}
				}

				var failures = Game.Scripting.Run<string>( $"return {test}.Run();" );
				results[test] = string.IsNullOrEmpty( failures ) ? "pass" : failures;
			}
			catch ( Exception e )
			{
				results[test] = "threw: " + e.Message;
			}
		}
	}

	// Destroy is deferred. Let the chip teardown callbacks remove their spawned
	// holograms before unloading the script types that own those callbacks.
	if ( addon == "circuit" || addon == "integration" )
	{
		var unloading = Sandbox.Application.FrameCount;
		for ( var wait = 0; wait < 200 && Sandbox.Application.FrameCount - unloading < 2; wait++ )
			await System.Threading.Tasks.Task.Delay( 10, cancellationToken );
		if ( Sandbox.Application.FrameCount - unloading < 2 )
			results["cleanup"] = "The harness did not advance before script unload.";
	}

	// Reload Sandbox scripts. Scene cleanup belongs to the fixtures.
	var reset = Game.Scripting.LoadFiles( sandbox );
	if ( !reset.Success ) results["unload"] = "could not unload: " + string.Join( " | ", reset.Diagnostics.Take( 5 ) );

	report[addon] = results;
}

return report;
