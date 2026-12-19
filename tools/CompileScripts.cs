// Body for sbox-cli run_csharp, used by tools/Check.ps1 -Compile through tools/Harness.ps1.
// __ROOT__ is the repo root and __ADDONS__ a comma-separated list of addon folders.
// Run it in the harness editor, which mounts no addon, so nothing is loaded twice.
//
// Compiles each addon's .csx (and its Tests/*.csx) with the engine's own script compiler and
// returns the diagnostics: { "<addon>": "ok" | [ "file(line,col): message", ... ] }.

var root = @"__ROOT__";
var addons = "__ADDONS__".Split( ',', StringSplitOptions.RemoveEmptyEntries );
var report = new Dictionary<string, object>();

// Removes the given script files. RemoveFile refuses while another loaded file depends on a
// file's types, so keep sweeping until a pass removes nothing. Returns the files still loaded.
List<string> Unload( IEnumerable<string> names )
{
	var left = names.Reverse().ToList();
	while ( left.Count > 0 )
	{
		var next = left.Where( n => !Game.Scripting.RemoveFile( n ).Success ).ToList();
		if ( next.Count == left.Count ) break;
		left = next;
	}
	return left;
}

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

	// Clear what an earlier check or test run of this addon may have left loaded.
	Unload( sources.Select( s => s.Name ).Concat( sources.Select( s => s.Name.Replace( "buildkit_check/", "buildkit_test/" ) ) ) );

	// A file can refer to types in files loaded after it, so load the whole set first, then
	// reload each file and keep only that second pass's diagnostics.
	foreach ( var (name, text) in sources ) Game.Scripting.LoadFile( name, text );

	var problems = new List<string>();
	foreach ( var (name, text) in sources )
		problems.AddRange( Game.Scripting.LoadFile( name, text ).Diagnostics.Select( d => d.ToString() ) );

	var stuck = Unload( sources.Select( s => s.Name ) );
	if ( stuck.Count > 0 ) problems.Add( "harness: could not unload " + string.Join( ", ", stuck ) );

	report[addon] = problems.Count == 0 ? (object)"ok" : problems.Distinct().ToList();
}

return report;
