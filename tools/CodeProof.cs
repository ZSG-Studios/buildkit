// Body for sbox-cli run_csharp, used by tools/Harness.ps1: compares the scripts and texts this game has loaded with
// the files on disk, by content. A joined game never gets *.server.csx. __REPAIR__ true offers other texts again.
var assets = @"__ASSETS__";
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var field = Game.Scripting.GetType().GetField( "_namedFiles", flags );
if ( field is null ) throw new Exception( "The engine's ScriptSystem changed; update tools/CodeProof.cs." );
var loaded = ((Dictionary<string, string>)field.GetValue( Game.Scripting )).ToDictionary( x => x.Key.TrimStart( '/' ).ToLowerInvariant(), x => x.Value );
string Plain( string text ) => text.TrimStart( '\uFEFF' ).Replace( "\r\n", "\n" );
var joined = Sandbox.Networking.IsClient;

var same = 0;
var other = new List<string>();
var present = new HashSet<string>();
foreach ( var path in System.IO.Directory.GetFiles( assets, "*.csx", System.IO.SearchOption.AllDirectories ) )
{
	var name = System.IO.Path.GetRelativePath( assets, path ).Replace( '\\', '/' ).ToLowerInvariant();
	present.Add( name );
	if ( joined && name.EndsWith( ".server.csx" ) ) continue;
	if ( !loaded.TryGetValue( name, out var source ) ) other.Add( name + " (not loaded)" );
	else if ( Plain( source ) != Plain( System.IO.File.ReadAllText( path ) ) ) other.Add( name );
	else same++;
}
var ours = new[] { "circuit/", "blueprint/", "stack/", "align/", "access/", "safeguard/", "sign/", "surface/", "buildkit_tests/", "turret/" };
other.AddRange( loaded.Keys.Where( x => ours.Any( x.StartsWith ) && !present.Contains( x ) ).Select( x => x + " (no longer on disk)" ) );

var texts = 0;
var stale = new List<string>();
void ReadTexts()
{
	texts = 0;
	stale.Clear();
	foreach ( var folder in System.IO.Directory.GetDirectories( assets ) )
	{
		var addon = System.IO.Path.GetFileName( folder );
		var file = System.IO.Path.Combine( folder, addon + ".lang" );
		if ( !System.IO.File.Exists( file ) ) continue;
		foreach ( var phrase in System.Text.Json.Nodes.JsonNode.Parse( System.IO.File.ReadAllText( file ) ).AsObject() )
		{
			if ( phrase.Value is not System.Text.Json.Nodes.JsonObject words || words["en"] is null ) continue;
			texts++;
			if ( Sandbox.Language.GetPhrase( addon + "." + phrase.Key ) != (string)words["en"] ) stale.Add( addon + "." + phrase.Key );
		}
	}
}
ReadTexts();
if ( __REPAIR__ && stale.Count > 0 )
{
	// The engine reads the compiled texts and misses their change behind the Play junctions, like that of scripts.
	var add = typeof( Sandbox.BaseFileSystem ).GetMethod( "AddChangedFile", flags );
	foreach ( var addon in stale.Select( x => x.Split( '.' )[0] ).Distinct() ) add.Invoke( Sandbox.FileSystem.Mounted, new object[] { "/" + addon + "/" + addon + ".lang_c" } );
	await Task.Delay( 2500 );
	ReadTexts();
}
return new { joined, same, other, texts, stale };
