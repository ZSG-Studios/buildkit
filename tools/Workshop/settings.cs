// Tool settings are saved to disk when a tool is put away. remember: the current tool's values, before a picture changes
// them. restore: put them all back and save them.
var command = "__COMMAND__";
var key = "buildkit.workshop.tools";
var saved = AppDomain.CurrentDomain.GetData( key ) as Dictionary<string, Dictionary<string, object>> ?? new();
bool IsTool( Type type ) { for ( var t = type; t is not null; t = t.BaseType ) if ( t.Name == "ToolMode" ) return true; return false; }
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly;
IEnumerable<System.Reflection.PropertyInfo> Settings( Type type ) => type.GetProperties( flags ).Where( p => p.CanRead && p.CanWrite &&
	p.GetIndexParameters().Length == 0 && p.GetCustomAttributes( typeof( PropertyAttribute ), true ).Length > 0 );
var tools = Game.ActiveScene.GetAllObjects( false ).SelectMany( o => o.Components.GetAll<Component>( FindMode.EverythingInSelf ) )
	.Where( c => IsTool( c.GetType() ) && !c.IsProxy ).ToList();
if ( command == "remember" )
{
	var tool = tools.FirstOrDefault( c => c.Active );
	if ( tool is null ) throw new Exception( "No tool is out." );
	if ( !saved.ContainsKey( tool.GetType().Name ) )
		saved[tool.GetType().Name] = Settings( tool.GetType() ).ToDictionary( p => p.Name, p => p.GetValue( tool ) );
	AppDomain.CurrentDomain.SetData( key, saved );
	return new { problem = "" };
}
var missed = new List<string>();
foreach ( var entry in saved )
{
	var tool = tools.FirstOrDefault( c => c.GetType().Name == entry.Key );
	if ( tool is null ) { missed.Add( entry.Key ); continue; }
	foreach ( var p in Settings( tool.GetType() ) ) if ( entry.Value.TryGetValue( p.Name, out var value ) ) p.SetValue( tool, value );
	var mode = tool.GetType();
	while ( mode.Name != "ToolMode" ) mode = mode.BaseType;
	mode.Assembly.GetTypes().First( t => t.Name == "CookieSourceExtensions" )
		.GetMethod( "SaveCookies", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public ).Invoke( null, new object[] { tool } );
}
AppDomain.CurrentDomain.SetData( key, null );
return new { problem = missed.Count == 0 ? "" : "Not found: " + string.Join( ", ", missed ) };
