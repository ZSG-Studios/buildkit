// Body for sbox-cli run_csharp, used by tools/Test.ps1 through tools/Harness.ps1.
// __ROOT__ is the repo root, __ADDONS__ a comma-separated list of addon folders and __FILTER__
// an optional test class name filter (substring, empty for all).
//
// Runs in the harness editor while it is in play mode, so the scene has a host, a player and
// Sandbox's systems. For each addon it loads the addon's scripts and its Tests/*.csx, then calls
// every test class: a file Tests/<Name>.csx declares `public static class <Name>` with
// `public static string Run()`, which returns "" when every check passed, or the failures.
// Scripts are removed again afterwards, so runs don't leak into each other. As in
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
				var failures = Game.Scripting.Run<string>( $"return {test}.Run();" );
				results[test] = string.IsNullOrEmpty( failures ) ? "pass" : failures;
			}
			catch ( Exception e )
			{
				results[test] = "threw: " + e.Message;
			}
		}
	}

	// Back to Sandbox's scripts alone. This also clears anything an earlier run left behind.
	var reset = Game.Scripting.LoadFiles( sandbox );
	if ( !reset.Success ) results["unload"] = "could not unload: " + string.Join( " | ", reset.Diagnostics.Take( 5 ) );

	report[addon] = results;
}

return report;
