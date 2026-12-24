// run_csharp body, in play: names every Workshop addon that is mounted or would be mounted. Empty when none.
// A published Buildkit item carries the same script paths as this checkout, so none may be loaded in tests.
var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
Type Find( string name ) => AppDomain.CurrentDomain.GetAssemblies().Select( a => a.GetType( name ) ).First( t => t is not null );
object Read( object from, string name ) => from.GetType().GetProperty( name, flags )?.GetValue( from ) ?? from.GetType().GetField( name, flags )?.GetValue( from );

// The game that is loaded, and facepunch.sandbox, whose settings every Buildkit editor shares.
var running = (string)Find( "Sandbox.Application" ).GetProperty( "GameIdent", flags )?.GetValue( null );
var found = new List<string>();
foreach ( var game in new[] { "facepunch.sandbox", running }.Where( x => !string.IsNullOrEmpty( x ) ).Distinct() )
{
	var task = (Task)Find( "Sandbox.WorkshopAddons" ).GetMethod( "GetEnabledAddonsAsync", flags )
		.Invoke( null, new object[] { game, default( System.Threading.CancellationToken ) } );
	await task;
	found.AddRange( ((System.Collections.IEnumerable)Read( task, "Result" )).Cast<object>()
		.Select( x => $"enabled {Read( x, "Id" )} {Read( x, "Title" )}" ) );
}

var dll = Find( "Sandbox.GameInstanceDll" ).GetProperty( "Current", flags ).GetValue( null );
var items = (System.Collections.IDictionary)Read( Read( dll, "WorkshopItems" ), "items" );
foreach ( System.Collections.DictionaryEntry entry in items )
{
	var mount = Read( entry.Value, "Mount" );
	found.Add( $"mounted {entry.Key} {(mount is null ? "" : Read( mount, "Title" ))}" );
}

return string.Join( "; ", found.Distinct() );
