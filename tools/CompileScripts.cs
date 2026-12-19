// Body for sbox-cli run_csharp, used by tools/Check.ps1 -Compile through tools/Harness.ps1.
// __ROOT__ is the repo root and __ADDONS__ a comma-separated list of addon folders.
// Run it in the harness editor, which mounts no addon, so nothing is loaded twice.
//
// Compiles each addon's .csx (and its Tests/*.csx) with the engine's own script compiler and
// returns the diagnostics: { "<addon>": "ok" | [ "file(line,col): message", ... ] }.

var root = @"__ROOT__";
var addons = "__ADDONS__".Split( ',', StringSplitOptions.RemoveEmptyEntries );
var report = new Dictionary<string, object>();

foreach ( var addon in addons )
{
	var folders = new[] { System.IO.Path.Combine( root, addon, "Assets" ), System.IO.Path.Combine( root, addon, "Tests" ) };
	var sources = new List<(string Name, string Text)>();
	foreach ( var folder in folders.Where( System.IO.Directory.Exists ) )
	{
		foreach ( var file in System.IO.Directory.GetFiles( folder, "*.csx", System.IO.SearchOption.AllDirectories ) )
		{
			var name = "buildkit_check/" + addon + "/" + System.IO.Path.GetRelativePath( root, file ).Replace( '\\', '/' );
			sources.Add( (name, await System.IO.File.ReadAllTextAsync( file, cancellationToken )) );
		}
	}

	// A file can refer to types in files loaded after it, so load the whole set first, then
	// reload each file and keep only that second pass's diagnostics.
	foreach ( var (name, text) in sources ) Game.Scripting.LoadFile( name, text );

	var problems = new List<string>();
	foreach ( var (name, text) in sources )
		problems.AddRange( Game.Scripting.LoadFile( name, text ).Diagnostics.Select( d => d.ToString() ) );

	foreach ( var (name, _) in sources ) Game.Scripting.RemoveFile( name );

	report[addon] = problems.Count == 0 ? (object)"ok" : problems.Distinct().ToList();
}

return report;
