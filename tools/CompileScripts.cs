// Body for sbox-cli run_csharp, used by tools/Check.ps1 -Compile through tools/Harness.ps1.
// __ROOT__ is the repo root, __ADDONS__ a comma-separated list of addon folders and __SANDBOX__
// Sandbox's Assets folder. Run it in the harness editor, which mounts no addon.
//
// Compiles each addon's .csx (and its Tests/*.csx) with the engine's own script compiler and
// returns the diagnostics: { "<addon>": "ok" | [ "file(line,col): message", ... ] }.
//
// Every script publication compiles a new assembly that the editor never fully frees, so an
// addon is loaded in ONE LoadFiles call and unloaded in one more. LoadFiles replaces the whole
// named-script set, so each call also passes Sandbox's own scripts, under the names the editor
// gave them (their path below Assets, lower case). Unchanged, they keep running untouched.

var root = @"__ROOT__";
var addons = "__ADDONS__".Split( ',', StringSplitOptions.RemoveEmptyEntries );
var report = new Dictionary<string, object>();

var sandbox = new Dictionary<string, string>();
foreach ( var file in System.IO.Directory.GetFiles( @"__SANDBOX__", "*.csx", System.IO.SearchOption.AllDirectories ) )
	sandbox[System.IO.Path.GetRelativePath( @"__SANDBOX__", file ).Replace( '\\', '/' ).ToLowerInvariant()] = await System.IO.File.ReadAllTextAsync( file, cancellationToken );

foreach ( var addon in addons )
{
	var files = new Dictionary<string, string>( sandbox );
	// "integration" is not an addon: it loads all four addons together with integration/Tests.
	var folders = addon == "integration"
		? new[] { "circuit/Assets", "blueprint/Assets", "stack/Assets", "align/Assets", "integration/Tests" }
		: new[] { addon + "/Assets", addon + "/Tests" };
	foreach ( var folder in folders )
	{
		var path = System.IO.Path.Combine( root, folder );
		if ( !System.IO.Directory.Exists( path ) ) continue;
		foreach ( var file in System.IO.Directory.GetFiles( path, "*.csx", System.IO.SearchOption.AllDirectories ) )
			files["buildkit_check/" + addon + "/" + System.IO.Path.GetRelativePath( root, file ).Replace( '\\', '/' )] = await System.IO.File.ReadAllTextAsync( file, cancellationToken );
	}

	var problems = Game.Scripting.LoadFiles( files ).Diagnostics.Select( d => d.ToString() ).Distinct().ToList();

	// Back to Sandbox's scripts alone. This also clears anything an earlier run left behind.
	var reset = Game.Scripting.LoadFiles( sandbox );
	if ( !reset.Success ) problems.Add( "harness: could not unload: " + string.Join( " | ", reset.Diagnostics.Take( 5 ) ) );

	report[addon] = problems.Count == 0 ? (object)"ok" : problems;
}

return report;
