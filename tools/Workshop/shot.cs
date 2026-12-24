// One 1920x1080 picture, or the reason there is none.
var scene = Game.ActiveScene;
if ( __PRESSED__ )
{
	for ( var i = 0; i < 200 && !scene.Children.Any( x => x.Name == "workshop_pressed" ); i++ ) await System.Threading.Tasks.Task.Delay( 25, cancellationToken );
	if ( !scene.Children.Any( x => x.Name == "workshop_pressed" ) ) return new { problem = "The key was not pressed." };
	await System.Threading.Tasks.Task.Delay( 500, cancellationToken );
}
var camera = __FREE__ ? scene.Children.FirstOrDefault( x => x.Name == "workshop_camera" )?.GetComponent<CameraComponent>() : scene.Camera;
if ( !camera.IsValid() ) return new { problem = "No camera." };

var panels = scene.GetAllComponents<ScreenPanel>().Select( x => x.GetPanel() ).Concat( scene.GetAllComponents<Sandbox.WorldPanel>().Select( x => x.GetPanel() ) )
	.Where( x => x is not null ).ToList();
var real = AppDomain.CurrentDomain.GetData( "buildkit.workshop.names" ) as HashSet<string>;
if ( real is null ) return new { problem = "Account names are not hidden." };
foreach ( var label in panels.SelectMany( x => x.Descendants ).OfType<Sandbox.UI.Label>() )
	if ( label.IsVisible && label.Text is { } text && real.Any( name => text.Contains( name, StringComparison.OrdinalIgnoreCase ) ) )
		return new { problem = "An account name is on screen." };

var menu = scene.Children.FirstOrDefault( x => x.Name == "workshop_menu" )?.GetComponent<ScreenPanel>().GetPanel().Descendants.FirstOrDefault( x => x.GetType().Name == "ToolsMenu" );
if ( menu is not null )
{
	var box = menu.Box.Rect;
	if ( box.Width < 400 || box.Height < 600 || box.Left < 0 || box.Top < 0 || box.Right > Screen.Width || box.Bottom > Screen.Height )
		return new { problem = $"The menu is not whole on screen: {box}" };
}

var bitmap = new Bitmap( 1920, 1080 );
try
{
	camera.RenderToBitmap( bitmap, true );
	System.IO.File.WriteAllBytes( @"__OUT__", bitmap.ToPng() );
}
finally { bitmap.Dispose(); }
return new { problem = "" };
