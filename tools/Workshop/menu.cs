// Sandbox's own tools menu, where the Inspect menu puts it (2% margins under the 40 px bar, 583 px wide). It is opened on
// its own panel because the real menu moves the tool's aim to the mouse, and the aim must stay on the build.
var scene = Game.ActiveScene;
var command = "__COMMAND__";
using var scope = scene.Push();
var holder = scene.GetAllObjects( false ).FirstOrDefault( x => x.Name == "workshop_menu" );
if ( command == "close" ) { holder?.DestroyImmediate(); return new { problem = "" }; }
if ( command == "pick-builder" )
{
	var builder = holder?.GetComponent<ScreenPanel>().GetPanel().Descendants.FirstOrDefault( x => x.HasClass( "sg-builder" ) );
	if ( builder is null ) return new { problem = "No second player is listed." };
	builder.CreateEvent( new Sandbox.UI.MousePanelEvent( "onclick", builder, "mouseleft" ) );
	return new { problem = "" };
}
// Presses the open Safeguard page's button with the caption in FOLDER.
if ( command == "page-button" )
{
	var caption = holder?.GetComponent<ScreenPanel>().GetPanel().Descendants.OfType<Sandbox.UI.Label>()
		.FirstOrDefault( x => x.Text == "__FOLDER__" && x.Parent.HasClass( "sg-btn" ) );
	if ( caption is null ) return new { problem = "No button says __FOLDER__." };
	caption.Parent.CreateEvent( new Sandbox.UI.MousePanelEvent( "onclick", caption.Parent, "mouseleft" ) );
	return new { problem = "" };
}
holder?.DestroyImmediate();
holder = new GameObject( false, "workshop_menu" );
holder.NetworkMode = NetworkMode.Never;
holder.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
var canvas = holder.AddComponent<ScreenPanel>();
canvas.ZIndex = 250;
canvas.HideInScreenshots = false;
holder.Enabled = true;
var frame = canvas.GetPanel().AddChild<Sandbox.UI.Panel>();
frame.Style.Position = Sandbox.UI.PositionMode.Absolute;
frame.Style.Right = Sandbox.UI.Length.Pixels( 38 );
frame.Style.Top = Sandbox.UI.Length.Pixels( 78 );
frame.Style.Bottom = Sandbox.UI.Length.Pixels( 38 );
frame.Style.Width = Sandbox.UI.Length.Pixels( 583 );
var menu = (Sandbox.UI.TabPanel)Game.TypeLibrary.GetTypes<Sandbox.UI.Panel>().Single( x => x.TargetType.Name == "ToolsMenu" ).Create<Sandbox.UI.Panel>();
frame.AddChild( menu );
menu.Style.Width = Sandbox.UI.Length.Percent( 100 );
menu.Style.Height = Sandbox.UI.Length.Percent( 100 );
var wanted = "__PAGE__" == "safeguard" ? "UtilityTab" : "__PAGE__" == "circuit" ? "CircuitTab" : "ToolsTab";
var tab = menu.TabBar.Tabs.Single( x => x.UserData is Sandbox.UI.Panel p && p.GetType().Name == wanted );
menu.TabBar.SelectTab( tab );
var page = (Sandbox.UI.Panel)tab.UserData;
if ( wanted == "UtilityTab" )
{
	var type = Game.TypeLibrary.GetTypes<Sandbox.UI.Panel>().Single( x => x.TargetType.Name == "SafeguardUtilityPage" ).TargetType;
	page.GetType().GetMethod( "OnSelectPage", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic ).Invoke( page, new object[] { type } );
	page.StateHasChanged();
}
await System.Threading.Tasks.Task.Delay( 800, cancellationToken );
if ( "__FOLDER__" != "" )
{
	var browser = page.Descendants.FirstOrDefault( x => x.GetType().Name == "BlueprintBrowser" );
	if ( browser is null ) return new { problem = "The Blueprint library is not in the menu." };
	browser.GetType().GetMethod( "Open" ).Invoke( browser, new object[] { "__FOLDER__" } );
}
return new { problem = "" };
