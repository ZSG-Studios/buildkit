// run_csharp body for Test-CircuitHelpInput.ps1. Drives the Circuit guide with engine input events, the same
// entry points a real keyboard and mouse use, and returns what failed. __BREAK__ disables the guide-key driver,
// which must make this fail. It also places a button in front of the player: aiming shows nothing, the key
// opens that part, and the key stays quiet while a text field has the keyboard.
var statics = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
var router = typeof( Sandbox.Input ).Assembly.GetType( "Sandbox.Engine.InputRouter" );
var failed = new List<string>();
var passed = new List<string>();
void Check( bool ok, string what ) { (ok ? passed : failed).Add( what ); }

void Send( string method, params object[] values )
{
	var target = router.GetMethods( statics ).First( x => x.Name == method && x.GetParameters().Length == values.Length );
	var types = target.GetParameters();
	target.Invoke( null, values.Select( ( x, i ) => types[i].ParameterType.IsEnum
		? Enum.Parse( types[i].ParameterType, (string)x ) : Convert.ChangeType( x, types[i].ParameterType ) ).ToArray() );
}

async Task Key( string name )
{
	Send( "OnKey", name, name, true, false );
	// A keyboard sends the typed character along with a letter or number key.
	if ( name.Length == 5 ) Send( "OnText", name.Substring( 4 ).ToLowerInvariant() );
	await Task.Delay( 150 );
	Send( "OnKey", name, name, false, false );
	await Task.Delay( 600 );
}

bool Run( string code ) => Game.Scripting.Run<bool>( code );
bool IsOpen() => Run( "return CircuitHelpPanel.IsOpen();" );
int Listed() => Game.Scripting.Run<int>( "return CircuitHelpPanel.Current()?.Listed().Count() ?? -1;" );
string Selected() => Game.Scripting.Run<string>( "return CircuitHelpPanel.Current()?.Selected;" );

List<Sandbox.UI.Panel> Panels( string classes )
{
	var screen = Game.ActiveScene.GetAllComponents<ScreenPanel>().FirstOrDefault( x => x.GameObject.Name == "circuit_help_guide" );
	if ( screen is null ) return new();
	var found = new List<Sandbox.UI.Panel>();
	void Walk( Sandbox.UI.Panel panel )
	{
		if ( classes.Split( ' ' ).All( panel.HasClass ) ) found.Add( panel );
		foreach ( var child in panel.Children ) Walk( child );
	}
	Walk( screen.GetPanel() );
	return found;
}

async Task Click( Sandbox.UI.Panel panel )
{
	var at = panel.Box.Rect.Center;
	Send( "OnMousePositionChange", at.x, at.y, 1f, 1f );
	// Press only once the UI has the pointer over the target. If it never does, say so: the click check after it then has a reason.
	for ( var i = 0; i < 60 && !panel.PseudoClass.HasFlag( Sandbox.UI.PseudoClass.Hover ); i++ ) await Task.Delay( 50 );
	if ( !panel.PseudoClass.HasFlag( Sandbox.UI.PseudoClass.Hover ) )
		failed.Add( $"the pointer never reached '{panel.Classes}' at {panel.Box.Rect} (mouse {Mouse.Position}, screen {Screen.Size})" );
	await Task.Delay( 50 );
	Send( "OnMouseButton", "MouseLeft", true, 1 );
	await Task.Delay( 120 );
	Send( "OnMouseButton", "MouseLeft", false, 1 );
	await Task.Delay( 500 );
}

// The part that makes the driver in a real game is the hook on a spawned Circuit part.
Game.Scripting.Run<bool>( "CircuitHelpDriver.Ensure( Game.ActiveScene ); return true;" );
foreach ( var driver in Game.ActiveScene.GetAllComponents<Component>().Where( x => x.GetType().Name == "CircuitHelpDriver" ) )
	driver.Enabled = !__BREAK__;

if ( IsOpen() ) await Key( "KEY_ESCAPE" );
var key = "KEY_" + Game.Scripting.Run<string>( "return CircuitHelpKey.Current().ToUpperInvariant();" );

string Start() => Game.Scripting.Run<string>( "return CircuitHelpData.Items().First().Id;" );
void Remove( string name )
{
	foreach ( var go in Game.ActiveScene.Children.Where( x => x.Name == name ).ToList() ) go.Destroy();
}

// A part right in front of the eyes.
Run( "var player = Player.FindLocalPlayer(); var ray = player.EyeTransform.ForwardRay;" +
	"var go = new GameObject( true, \"help_aim\" ); go.WorldPosition = ray.Position + ray.Forward * 60f;" +
	"var part = CircuitCatalog.Find( \"input.button\" ).Create( go ); part.CatalogId = \"input.button\";" +
	"go.AddComponent<BoxCollider>().Scale = 24f; return true;" );
await Task.Delay( 800 );
Check( !Game.ActiveScene.GetAllComponents<ScreenPanel>().Any( x => x.GameObject.Name.StartsWith( "circuit_help" ) ),
	"aiming at a part shows nothing" );

await Key( key );
Check( Selected() == "input.button", $"the guide key opens the aimed part ({Selected()})" );
var opened = IsOpen();
await Key( key );
var closed = opened && !IsOpen();
Check( closed, "pressed again it closes" );

// Another screen's text field has the keyboard, as chat does.
Run( "var go = new GameObject( true, \"help_typing\" ); go.AddComponent<ScreenPanel>(); return true;" );
await Task.Delay( 300 );
Run( "var go = Game.ActiveScene.Children.First( x => x.Name == \"help_typing\" );" +
	"var entry = go.GetComponent<ScreenPanel>().GetPanel().AddChild<Sandbox.UI.TextEntry>(); entry.Focus(); return true;" );
await Task.Delay( 500 );
await Key( key );
var quiet = !IsOpen();
Remove( "help_typing" );
await Task.Delay( 500 );
await Key( key );
Check( closed && quiet && IsOpen(), "the guide key does nothing while typing in a text field, and works after it" );
if ( IsOpen() ) await Key( "KEY_ESCAPE" );

// Opened on a port, its row is marked and in view.
Run( "var part = Game.ActiveScene.Children.First( x => x.Name == \"help_aim\" ).GetComponent<CircuitComponent>();" +
	"CircuitHelpPanel.OpenAt( part, part.Ports.Outputs[part.Ports.Outputs.Count - 1] ); return true;" );
await Task.Delay( 900 );
Check( Run( "var panel = CircuitHelpPanel.Current(); var row = panel?.AimedRow;" +
	"return row.IsValid() && row.HasClass( \"aimed\" ) && row.Box.Rect.Height > 0 && row.Box.Rect.Bottom <= panel.Box.Rect.Bottom;" ),
	"opened on a port, its row is marked and in view" );
if ( IsOpen() ) await Key( "KEY_ESCAPE" );

Remove( "help_aim" );
await Task.Delay( 500 );
await Key( key );
Check( IsOpen() && Selected() == Start(), $"aiming at nothing opens the start page ({Selected()})" );
if ( IsOpen() ) await Key( "KEY_ESCAPE" );

await Key( key );
Check( IsOpen(), "the guide key opens the guide" );
Check( router.GetProperty( "KeyboardFocusPanel", statics )?.GetValue( null )?.ToString().Contains( "CircuitHelp" ) == true, "the open guide has keyboard focus" );
if ( IsOpen() )
{
	var rows = Panels( "help-part" );
	Check( rows.Count > 6, "parts are listed" );
	if ( rows.Count > 6 )
	{
		var before = Selected();
		await Click( rows[6] );
		Check( Selected() != before && Selected() == rows[6].UserData as string, "clicking a row opens its page" );
	}

	// Rebinding runs the capture and the saved key, which nothing else here reaches.
	var original = Game.Scripting.Run<string>( "return CircuitHelpKey.Current();" );
	try
	{
		await Click( Panels( "help-key" ).FirstOrDefault() );
		await Key( "KEY_J" );
		Check( Run( "return CircuitHelpKey.Current() == \"j\";" ), "the guide key can be rebound" );
		await Key( "KEY_ESCAPE" );
		await Key( "KEY_J" );
		Check( IsOpen(), "the rebound key opens the guide" );
	}
	finally { Run( $"return CircuitHelpKey.Rebind( \"{original}\" );" ); }
	if ( !IsOpen() ) await Key( key );

	// A long page opens at its top. Add is Circuit's own: an add-on's page is only there once that add-on has loaded.
	if ( IsOpen() ) await Key( "KEY_ESCAPE" );
	Run( "CircuitHelpPanel.Open( \"gate.add\" ); return true;" );
	await Task.Delay( 900 );
	var long1 = Panels( "help-page" ).FirstOrDefault();
	Check( Selected() == "gate.add" && long1 is not null && long1.HasScrollY && long1.ScrollOffset.y == 0,
		$"a long page opens at its top ({Selected()}, scrolls {long1?.HasScrollY}, at {long1?.ScrollOffset.y})" );
	if ( IsOpen() ) await Key( "KEY_ESCAPE" );
	await Key( key );

	var search = Panels( "help-search" ).FirstOrDefault();
	var all = Listed();
	await Click( search );
	foreach ( var letter in "lamp" )
	{
		Send( "OnText", letter.ToString() );
		await Task.Delay( 60 );
	}
	await Task.Delay( 500 );
	Check( Listed() > 0 && Listed() < all, $"typing in the search box filters the list ({Listed()} of {all})" );
	await Key( key );
	Check( IsOpen(), "the guide key types, not closes, while searching" );

	var close = Panels( "help-close" ).FirstOrDefault();
	if ( close is not null ) await Click( close );
	Check( !IsOpen(), "the close button closes the guide" );

	await Key( key );
	Check( IsOpen(), "the guide reopens" );
	await Key( "KEY_ESCAPE" );
	Check( !IsOpen(), "Escape closes the guide" );
	await Key( key );
	await Key( key );
	Check( !IsOpen(), "the guide key closes the guide again" );
}

foreach ( var driver in Game.ActiveScene.GetAllComponents<Component>().Where( x => x.GetType().Name == "CircuitHelpDriver" ) )
	driver.Enabled = true;
return new { passed, failed };
