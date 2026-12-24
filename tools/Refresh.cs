// Body for sbox-cli run_csharp, used by tools/Harness.ps1 while Play is stopped.
// Windows does not report changes behind the Play junctions, so the engine never reloads an addon
// script that was edited or added. Put those into the engine's own change queue: its watcher then
// reloads them exactly as it does a file that sits directly in Play.
// __STATE__ lists the mounted scripts as of the last refresh and its write time says when that was.
// Before the first one, __SINCE__ (the editor's start) is used.
var assets = System.IO.Path.Combine( @"__ROOT__", "__PLAY__", "Assets" );
var state = @"__STATE__";
var known = System.IO.File.Exists( state );
var since = known ? System.IO.File.GetLastWriteTimeUtc( state ) : new DateTime( __SINCE__, DateTimeKind.Utc );
var before = known ? System.IO.File.ReadAllLines( state ).ToHashSet() : new HashSet<string>();
var started = DateTime.UtcNow;

var mounted = Sandbox.FileSystem.Mounted;
var add = typeof( Sandbox.BaseFileSystem ).GetMethod( "AddChangedFile",
	System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic );
if ( add is null ) throw new Exception( "The engine no longer has BaseFileSystem.AddChangedFile; update tools/Refresh.cs." );

var present = new HashSet<string>();
var changed = new List<string>();
// Phrases, style sheets and prefabs need the same nudge as scripts.
foreach ( var file in new[] { "*.csx", "*.lang", "*.scss", "*.prefab" }.SelectMany( x => System.IO.Directory.GetFiles( assets, x, System.IO.SearchOption.AllDirectories ) ) )
{
	var name = "/" + System.IO.Path.GetRelativePath( assets, file ).Replace( '\\', '/' );
	present.Add( name );
	// A file added by a move or a checkout can keep an old write time.
	if ( System.IO.File.GetLastWriteTimeUtc( file ) > since || System.IO.File.GetCreationTimeUtc( file ) > since ||
		(known && !before.Contains( name )) )
		changed.Add( name );
}
changed.AddRange( before.Where( name => !present.Contains( name ) ) );
foreach ( var name in changed ) add.Invoke( mounted, new object[] { name } );
System.IO.File.WriteAllLines( state, present );
System.IO.File.SetLastWriteTimeUtc( state, started );
return changed;
