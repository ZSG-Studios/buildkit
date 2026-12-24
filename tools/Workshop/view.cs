// read: the view mode and the game's size. force: 1920x1080 through the editor's own view size. restore: what it was.
var command = "__COMMAND__";
var widget = Editor.SceneViewWidget.Current;
if ( widget is null ) return new { view = "", size = "", problem = "No scene view is open." };
var target = widget.GetGameTarget();
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
var key = "buildkit.workshop.view";
if ( command == "force" )
{
	var type = target.GetType();
	AppDomain.CurrentDomain.SetData( key, new object[] { type.GetProperty( "ForcedSize", flags ).GetValue( target ), type.GetProperty( "ForcedAspectRatio", flags ).GetValue( target ) } );
	widget.SetForceResolution( new Vector2( 1920, 1080 ) / target.Renderer.DpiScale );
}
if ( command == "restore" )
{
	if ( AppDomain.CurrentDomain.GetData( key ) is not object[] before ) return new { view = "", size = "", problem = "" };
	if ( before[0] is Vector2 forced ) widget.SetForceResolution( forced );
	else if ( before[1] is float aspect ) widget.SetForceAspect( aspect );
	else widget.SetFreeSize();
	AppDomain.CurrentDomain.SetData( key, null );
}
var pixels = target is null || target.Renderer is null ? Vector2.Zero : target.Renderer.Size * target.Renderer.DpiScale;
return new { view = widget.CurrentView.ToString(), size = $"{MathF.Round( pixels.x )}x{MathF.Round( pixels.y )}", problem = "" };
