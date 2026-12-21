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
foreach ( var addon in addons ) report[addon] = problems.Count == 0 ? (object)"ok" : problems;
return report;
