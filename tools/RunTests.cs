// Body for sbox-cli run_csharp, used by tools/Test.ps1 through tools/Harness.ps1.
// __ROOT__ is the repo root, __ADDONS__ a comma-separated list of addon folders and __FILTER__
// an optional test class name filter (substring, empty for all).
//
// Runs in the harness editor while it is in play mode, so the scene has a host, a player and
// Sandbox's systems. For each addon it loads the addon's scripts and its Tests/*.csx, then calls
// every test class: a file Tests/<Name>.csx declares `public static class <Name>` with
// `public static string Run()`, which returns "" when every check passed, or the failures.
// Scripts are removed again afterwards, so runs don't leak into each other.

var root = @"__ROOT__";
var addons = "__ADDONS__".Split( ',', StringSplitOptions.RemoveEmptyEntries );
var filter = "__FILTER__";
var report = new Dictionary<string, object>();

if ( !Game.IsPlaying ) return new { error = "The harness editor must be in play mode (tools/Test.ps1 starts it)." };

foreach ( var addon in addons )
{
	var sources = new List<(string Name, string Text)>();
	var tests = new List<string>();

	foreach ( var folder in new[] { "Assets", "Tests" } )
	{
		var path = System.IO.Path.Combine( root, addon, folder );
		if ( !System.IO.Directory.Exists( path ) ) continue;

		foreach ( var file in System.IO.Directory.GetFiles( path, "*.csx", System.IO.SearchOption.AllDirectories ) )
		{
			var name = "buildkit_test/" + addon + "/" + System.IO.Path.GetRelativePath( root, file ).Replace( '\\', '/' );
			sources.Add( (name, await System.IO.File.ReadAllTextAsync( file, cancellationToken )) );

			var className = System.IO.Path.GetFileNameWithoutExtension( file );
			if ( folder == "Tests" && className.EndsWith( "Tests" ) && (filter.Length == 0 || className.Contains( filter )) )
				tests.Add( className );
		}
	}

	foreach ( var (name, text) in sources ) Game.Scripting.LoadFile( name, text );

	var problems = new List<string>();
	foreach ( var (name, text) in sources )
		problems.AddRange( Game.Scripting.LoadFile( name, text ).Diagnostics.Select( d => d.ToString() ) );

	var results = new Dictionary<string, object>();
	if ( problems.Count > 0 )
	{
		results["compile"] = problems.Distinct().ToList();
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

	foreach ( var (name, _) in sources ) Game.Scripting.RemoveFile( name );

	report[addon] = results;
}

return report;
