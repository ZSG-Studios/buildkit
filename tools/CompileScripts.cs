// Read the actual mounted compiler state. Republishing files here invalidates live callbacks.
var addons = "__ADDONS__".Split( ',', StringSplitOptions.RemoveEmptyEntries );
var report = new Dictionary<string, object>();
if ( !Game.IsPlaying ) throw new Exception( "Buildkit Play is not running." );
var problems = Game.Scripting.Diagnostics.Select( d => d.ToString() ).Distinct().ToList();
if ( Game.Scripting.RequiresReload ) problems.Add( "A script reload is pending." );
if ( Game.Scripting.LastError is not null ) problems.Add( Game.Scripting.LastError.ToString() );
// A new junction may be visible on disk while the editor still has an older script set.
if ( addons.Contains( "safeguard" ) && problems.Count == 0 )
{
	try
	{
		if ( !Game.Scripting.Run<bool>( "return Game.ActiveScene.GetAllComponents<SafeguardHost>().Count() == 1;" ) )
			problems.Add( "Expected one Safeguard listener in Buildkit Play." );
	}
	catch ( Exception e ) { problems.Add( "Safeguard is unavailable in Play: " + e.Message ); }
}
// A type that failed to compile can leave no diagnostic on the files that declare it. So every type
// an addon declares on disk must also resolve in Play.
var declaration = new System.Text.RegularExpressions.Regex(
	@"^(?:public |internal )?(?:sealed |static |abstract |partial )*(?:class|interface|enum|record) (\w+)",
	System.Text.RegularExpressions.RegexOptions.Multiline );
foreach ( var addon in addons )
{
	var missing = new List<string>();
	foreach ( var folder in new[] { "Assets", "Tests" } )
	{
		var path = System.IO.Path.Combine( @"__ROOT__", addon, folder );
		if ( !System.IO.Directory.Exists( path ) ) continue;
		foreach ( var file in System.IO.Directory.GetFiles( path, "*.csx", System.IO.SearchOption.AllDirectories ) )
			foreach ( System.Text.RegularExpressions.Match match in declaration.Matches( System.IO.File.ReadAllText( file ) ) )
			{
				var type = match.Groups[1].Value;
				try { Game.Scripting.Run<string>( $"return typeof({type}).ToString();" ); }
				catch ( Exception ) { missing.Add( $"{System.IO.Path.GetFileName( file )}: {type} is not loaded in Play (look for its compile error)." ); }
			}
	}
	var found = problems.Concat( missing ).ToList();
	report[addon] = found.Count == 0 ? (object)"ok" : found;
}
return report;
