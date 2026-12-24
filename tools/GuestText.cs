// run_csharp body for Test-GuestText.ps1, run in a joined game and in the host's Play as the comparison.
// Resolves every key of every addon, then opens each tool's sheet, a part's port cards, the guide and a keypad, and
// reports raw keys on screen and empty labels. __KEYS__ is a file with one "<addon>.<key>" per line.
var statics = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
var router = typeof( Sandbox.Input ).Assembly.GetType( "Sandbox.Engine.InputRouter" );
void Send( string method, params object[] values )
{
	var target = router.GetMethods( statics ).First( x => x.Name == method && x.GetParameters().Length == values.Length );
	var types = target.GetParameters();
	target.Invoke( null, values.Select( ( x, i ) => types[i].ParameterType.IsEnum
		? Enum.Parse( types[i].ParameterType, (string)x ) : Convert.ChangeType( x, types[i].ParameterType ) ).ToArray() );
}

var keys = System.IO.File.ReadAllLines( @"__KEYS__" ).Where( x => x.Length > 0 ).ToArray();
var unresolved = keys.Where( key => { var text = Game.Language.GetPhrase( key ); return string.IsNullOrWhiteSpace( text ) || text.TrimStart( '#' ) == key; } ).ToList();

string[] ours = { "Align", "Blueprint", "Circuit", "Stack", "Sign", "Surface", "Safeguard", "Access" };
var rawKey = new System.Text.RegularExpressions.Regex( @"(^|\s)#?(access|align|blueprint|circuit|safeguard|sign|stack|surface)\.[a-z_]+[a-z0-9_.]*" );
var raw = new HashSet<string>();
var empty = new HashSet<string>();
var panels = new HashSet<string>();
var labels = 0;
void Walk( Sandbox.UI.Panel panel, string inside, string step )
{
	if ( panel is null || !panel.IsVisible ) return;
	var name = panel.GetType().Name;
	if ( ours.Any( x => name.StartsWith( x ) ) ) { inside = name; panels.Add( name ); }
	if ( panel is Sandbox.UI.Label label )
	{
		var text = label.Text ?? "";
		if ( text.Length > 0 ) labels++;
		if ( rawKey.IsMatch( text ) || text.StartsWith( "#" ) && text.Contains( '.' ) ) raw.Add( $"{step}: {text}" );
		if ( inside != "" && string.IsNullOrWhiteSpace( text ) ) empty.Add( $"{step}: {inside} .{string.Join( ".", panel.Class )} in .{string.Join( ".", panel.Parent?.Class ?? Array.Empty<string>() )}" );
	}
	foreach ( var child in panel.Children.ToArray() ) Walk( child, inside, step );
}
void Look( string step )
{
	foreach ( var root in Game.ActiveScene.GetAllComponents<PanelComponent>().Select( x => x.Panel )
		.Concat( Game.ActiveScene.GetAllComponents<ScreenPanel>().Select( x => x.GetPanel() ) ).ToArray() ) Walk( root, "", step );
}

var problems = new List<string>();
var inventory = Player.FindLocalPlayer().GameObject.Components.Get<PlayerInventory>( FindMode.EverythingInSelfAndDescendants );
var gun = inventory.GetWeapon<Toolgun>();
async Task Tool( string mode )
{
	inventory.SetToolMode( mode );
	inventory.SwitchWeapon( gun );
	await Task.Delay( 900 );
	if ( gun.GetCurrentMode()?.GetType().Name.ToLowerInvariant() != mode.Replace( "_", "" ) + "tool" ) problems.Add( $"{mode} did not become the tool ({gun.GetCurrentMode()?.GetType().Name})" );
}

Send( "OnKey", "KEY_Q", "KEY_Q", true, false );
await Task.Delay( 1000 );
foreach ( var mode in new[] { "align", "blueprint", "circuit_wire", "circuit_gate", "circuit_spawn", "circuit_chip", "circuit_door", "stack", "sign", "surface" } )
{
	await Tool( mode );
	Look( mode );
}
Send( "OnKey", "KEY_Q", "KEY_Q", false, false );
await Task.Delay( 500 );
// A pinned menu stays open: it covers the world, takes the click and hides the port cards.
if ( SpawnMenuHost.IsOpen )
{
	Send( "OnKey", "KEY_Q", "KEY_Q", true, false );
	await Task.Delay( 100 );
	Send( "OnKey", "KEY_Q", "KEY_Q", false, false );
	await Task.Delay( 600 );
}
if ( SpawnMenuHost.IsOpen ) problems.Add( "the spawn menu did not close" );

// A gate on the ground ahead through the tool's own click, then its port cards with the Wire tool.
await Tool( "circuit_gate" );
Player.FindLocalPlayer().Controller.EyeAngles = new Angles( 35, 0, 0 );
await Task.Delay( 400 );
Send( "OnMouseButton", "MouseLeft", true, 0 );
await Task.Delay( 150 );
Send( "OnMouseButton", "MouseLeft", false, 0 );
await Task.Delay( 1500 );
await Tool( "circuit_wire" );
var player = Player.FindLocalPlayer();
var part = Game.ActiveScene.GetAllComponents<Component>().Where( x => x.GetType().Name.StartsWith( "Circuit" ) && x.GameObject.Name != "circuit_port_cards" && x.GameObject.GetComponentInParent<Player>() is null
	&& x.GameObject.Components.Get<Collider>( FindMode.EverythingInSelfAndDescendants ) is not null ).OrderBy( x => x.WorldPosition.Distance( player.WorldPosition ) ).FirstOrDefault();
if ( part is null ) problems.Add( "the Gate tool's click placed no part" );
else player.Controller.EyeAngles = Rotation.LookAt( part.GameObject.GetBounds().Center - player.EyeTransform.Position ).Angles();
await Task.Delay( 1500 );
var cards = Game.ActiveScene.GetAllObjects( false ).FirstOrDefault( x => x.Name == "circuit_port_cards" && x.Enabled )?.GetComponent<Sandbox.WorldPanel>()?.GetPanel();
var before = labels;
if ( cards is not null ) Walk( cards, "CircuitPortCards", "port cards" );
if ( labels == before ) problems.Add( "no port cards with text showed" );
else panels.Add( "CircuitPortCards" );
Look( "port cards" );
__CARDS__

Game.Scripting.Run<bool>( "CircuitHelpPanel.Open( \"gate.add\" ); return true;" );
await Task.Delay( 1200 );
Look( "guide" );
return "keys=" + keys.Length + " unresolved=" + unresolved.Count + " labels=" + labels + " raw=" + raw.Count
	+ "\nUNRESOLVED " + string.Join( " ", unresolved.Take( 20 ) ) + "\nRAW " + string.Join( " | ", raw.Take( 20 ) )
	+ "\nPROBLEMS " + string.Join( " | ", problems ) + "\nPANELS " + string.Join( ",", panels.OrderBy( x => x ) )
	+ "\nEMPTY " + string.Join( " | ", empty.OrderBy( x => x ) );
