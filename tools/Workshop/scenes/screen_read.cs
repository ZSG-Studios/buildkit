// For Test-CameraScreens.ps1, on the host and in the joined game: what this machine shows of the marked Screen.
// picture = the Screen shows a feed's texture. own = the Camera Tablet would list the camera here.
var monitor = Game.ActiveScene.GetAllComponents<CircuitMonitor>().FirstOrDefault( x => x.GameObject.Tags.Has( "workshop_picture" ) );
var camera = Game.ActiveScene.GetAllComponents<CircuitFeedCamera>().FirstOrDefault( x => x.GameObject.Tags.Has( "workshop_picture" ) );
var feed = monitor.IsValid() ? monitor.ViewFor( Connection.Local ) : null;
var picture = Game.ActiveScene.GetAllComponents<Sandbox.WorldPanel>().Any( x => x.GameObject.Name == "circuit_monitor_surface" && x.GetPanel()?.Style.Opacity == 1f );
// drawn = a feed camera's target holds a rendered picture, by its pixels: a new target is see-through or magenta.
var drawn = Game.ActiveScene.GetAllObjects( false ).Where( x => x.IsValid() && x.Name == "circuit_feed_lens" )
	.Select( x => x.GetComponent<CameraComponent>( true )?.RenderTarget )
	.Any( x => x is not null && x.GetPixels().Any( c => c.a > 0 && !(c.r == 255 && c.g == 0 && c.b == 255) ) );
var pose = feed.IsValid() && feed.HasPose ? feed.FeedPose : default;
var at = pose.Position;
var facing = feed.IsValid() && feed.HasPose ? pose.Rotation.Forward : Vector3.Zero;
string Round( Vector3 v ) => $"{MathF.Round( v.x, 1 ) + 0f} {MathF.Round( v.y, 1 ) + 0f} {MathF.Round( v.z, 1 ) + 0f}";
return $"screen={monitor.IsValid()} feed={feed.IsValid()} picture={picture} drawn={drawn} own={CircuitFeedViewer.Owned( camera )} pose={Round( at )} / {Round( facing )}";
