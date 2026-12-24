// Body for sbox-cli run_csharp while Play is running: publishes a changed copy of one loaded script into
// the game, so live state is migrated as after a real edit. Nothing on disk changes. Replace __FILE__ with
// the end of the script's name (align/shared/alignhost.csx) and __CLASS__ with a class declared in it.
var scripting = Game.Scripting;
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var files = (Dictionary<string, string>)scripting.GetType().GetField( "_namedFiles", flags ).GetValue( scripting );
var name = files.Keys.First( x => x.EndsWith( "__FILE__", StringComparison.OrdinalIgnoreCase ) );
var declaration = new System.Text.RegularExpressions.Regex( @"(class __CLASS__\b[^{]*\{)" );
if ( !declaration.IsMatch( files[name] ) ) throw new Exception( $"{name} declares no class __CLASS__" );
var source = declaration.Replace( files[name], "$1\n\tpublic int ReloadProbe" + System.Random.Shared.Next( 1000000 ) + " => 0;", 1 );
var result = scripting.LoadFile( name, source );
return $"{name} published={result.Success}";
