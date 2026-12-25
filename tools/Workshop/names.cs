// hide: this editor shows neutral names instead of account names until Play stops. show: forget that again.
// The real names are kept in memory only, so shot.cs can refuse a picture that shows one.
var field = typeof( Connection ).GetField( "_filteredName", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic );
var key = "buildkit.workshop.names";
if ( "__COMMAND__" == "show" )
{
	foreach ( var c in Connection.All ) field.SetValue( c, null );
	AppDomain.CurrentDomain.SetData( key, null );
	return new { done = true };
}
var real = AppDomain.CurrentDomain.GetData( key ) as HashSet<string> ?? new HashSet<string>();
foreach ( var c in Connection.All )
{
	var shown = c.DisplayName;
	var name = field.GetValue( c );
	if ( name is null ) throw new Exception( "A player name could not be replaced." );
	var type = name.GetType();
	var source = (string)type.GetProperty( "Source" ).GetValue( name );
	var neutral = c.IsHost || Connection.All.Count == 1 ? "Builder" : "Riley";
	foreach ( var one in new[] { source, shown, c.Name } ) if ( !string.IsNullOrWhiteSpace( one ) && one != neutral ) real.Add( one );
	field.SetValue( c, Activator.CreateInstance( type, source, type.GetProperty( "SteamId" ).GetValue( name ), neutral ) );
	if ( c.DisplayName != neutral ) throw new Exception( "A player name was not replaced." );
}
AppDomain.CurrentDomain.SetData( key, real );
return new { done = true };
