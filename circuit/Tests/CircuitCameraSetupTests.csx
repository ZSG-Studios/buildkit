/// <summary>Checks setup pose, host authorization and local view lifetime without injecting input.</summary>
public static class CircuitCameraSetupTests
{
	public static string Run()
	{
		var caller = Connection.Local;
		var scene = Game.ActiveScene;
		if ( !Networking.IsHost || caller is null || Connection.All.Count() != 1 ||
			!scene.IsValid() || !scene.Camera.IsValid() || !Player.FindLocalPlayer().IsValid() )
			return "Camera setup requires a solo local player and main camera.";
		if ( scene.GetAllObjects( false ).Any( go => go.Name == "circuit_camera_setup" && go.IsValid() && !go.IsDestroyed ) )
			return "Camera setup fixture requires an idle view.";

		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var view = new CircuitCameraView();
		var mainCamera = scene.Camera;
		try
		{
			CheckHostAim( check, rig, caller );
			var feed = (CircuitFeedCamera)rig.Spawn( "display.camera", new Vector3( 120, 70, 850 ) );
			Ownable.Set( feed.GameObject, caller );
			feed.WorldRotation = Rotation.FromYaw( 35f );
			var housing = feed.WorldTransform;
			var startDirection = feed.PhysicalLens().Rotation.Forward;

			check.True( !view.Active && !view.Begin( null ) && !view.Active, "no view without a camera" );
			if ( !view.Begin( feed ) )
				return "Could not enter setup on the fixture's owned camera.";
			check.True( view.Active, "setup activates the view" );
			check.Near( startDirection, view.Direction.Forward, 0.01f, "setup starts along the physical lens" );
			var preview = scene.GetAllObjects( false ).FirstOrDefault( go =>
				go.IsValid() && !go.IsDestroyed && go.Name == "circuit_camera_setup" );
			var lens = preview?.GetComponent<CameraComponent>();
			check.True( lens.IsValid() && lens.Active && !lens.IsMainCamera && lens.RenderTarget is not null &&
				lens.RenderExcludeTags.Has( "firstperson" ) && lens.RenderExcludeTags.Has( "viewmodel" ),
				"the local render target excludes first-person hands and weapon models" );
			check.True( lens.RenderExcludeTags.Has( "debugoverlay" ), "tool lines and readouts are not in the setup view" );
			var groups = preview.GetComponent<ScreenPanel>().GetPanel().Descendants.Where( p => p.HasClass( "aim-group" ) ).ToList();
			check.True( groups.Count == 4 && groups.All( group => group.Children.Count( p => p.HasClass( "aim-caption" ) ) == 1 ) &&
				groups[2].Children.Count( p => p.HasClass( "aim-glyph" ) ) == 1 &&
				groups[3].Children.Count( p => p.HasClass( "aim-glyph" ) ) == 2, "wrapping keeps the set and leave bindings beside their captions" );
			check.True( scene.Camera == mainCamera, "the main player camera remains unchanged" );
			view.End();
			view.End();
			check.True( !view.Active, "leaving setup is idempotent" );
			check.True( preview is not null && (!preview.IsValid() || preview.IsDestroyed) && scene.Camera == mainCamera,
				"leaving retires the preview and keeps the main camera" );
			check.Near( housing.Position, feed.WorldPosition, 0.01f, "leaving setup does not move the housing" );
			check.Near( housing.Rotation.Forward, feed.WorldRotation.Forward, 0.01f, "leaving setup does not rotate the housing" );

			if ( !view.Begin( feed ) )
				return "Could not reenter setup for the lifecycle control.";
			feed.Enabled = false;
			check.True( !view.Update(), "disabling the selected feed invalidates the local view" );
			view.End();
			check.True( !view.Active, "disabled feed leaves no active view" );
			check.True( !view.Begin( feed ) && !view.Active, "a disabled feed cannot enter setup" );

			feed.Enabled = true;
			if ( !view.Begin( feed ) )
				return "Could not reenter setup for the ownership control.";
			Ownable.Set( feed.GameObject, null );
			check.True( !view.Update(), "ownership loss invalidates an existing view" );
			view.End();
			check.True( !view.Begin( feed ) && !view.Active, "ownership is required to enter setup" );
		}
		finally
		{
			view.End();
			rig.Dispose();
		}
		return check.Result();
	}

	static void CheckHostAim( CircuitCheck check, CircuitTestRig rig, Connection caller )
	{
		var feed = (CircuitFeedCamera)rig.Spawn( "display.camera", new Vector3( 160, 70, 850 ) );
		Ownable.Set( feed.GameObject, caller );
		var housingPosition = feed.WorldPosition;
		feed.WorldRotation = Rotation.FromYaw( 65f );
		var mount = feed.WorldRotation;
		var initial = feed.PhysicalLens();
		var direction = new Angles( -24f, 115f, 0f ).ToRotation();
		var projected = feed.PhysicalLens( direction );
		check.Near( direction.Forward, projected.Rotation.Forward, 0.01f, "preview uses world direction" );
		var pivot = feed.WorldTransform.PointToWorld( new Vector3( 2.4f, 0, 0.4f ) );
		check.Near( pivot + direction.Forward * (1.03f * feed.WorldScale.x), projected.Position, 0.01f,
			"rotated lens remains on its authored pivot radius" );
		check.Near( initial.Rotation.Forward, feed.PhysicalLens().Rotation.Forward, 0.01f, "preview leaves saved pose alone" );

		check.True( !feed.SetAim( null, direction ), "host rejects a missing caller" );
		check.True( !feed.SetAim( caller, new Rotation( float.NaN, 0, 0, 1 ) ), "host rejects nonfinite rotation" );
		check.True( !feed.SetAim( caller, new Rotation( 0, 0, 0, 2 ) ), "host rejects a non-unit rotation" );
		check.Near( initial.Rotation.Forward, feed.PhysicalLens().Rotation.Forward, 0.01f, "refusals preserve the original bearing" );
		check.True( feed.SetAim( caller, direction ), "host accepts the owner's finite world direction" );
		check.Near( projected.Position, feed.PhysicalLens().Position, 0.01f, "committed lens matches preview position" );
		check.Near( direction.Forward, feed.View().Rotation.Forward, 0.01f, "live unwired view uses the saved direction" );
		check.Near( housingPosition, feed.WorldPosition, 0.01f, "aiming preserves the housing position" );
		check.Near( mount.Forward, feed.WorldRotation.Forward, 0.01f, "aiming preserves the mount rotation" );

		var local = mount.Inverse * direction;
		check.Near( local.Forward, feed.AimOffset.Forward, 0.01f, "saved bearing is local to the housing" );
		feed.WorldRotation = Rotation.FromYaw( -16f );
		var movedDirection = (feed.WorldRotation * local).Forward;
		check.Near( movedDirection, feed.PhysicalLens().Rotation.Forward, 0.01f, "a moved housing carries its saved bearing" );
		check.True( !feed.SetAim( caller, Rotation.Identity ), "a second commit on the same camera is refused" );
		check.Near( movedDirection, feed.PhysicalLens().Rotation.Forward, 0.01f, "replay preserves the last bearing" );

		var stale = (CircuitFeedCamera)rig.Spawn( "display.camera", new Vector3( 200, 70, 850 ) );
		Ownable.Set( stale.GameObject, caller );
		var oldBearing = stale.PhysicalLens().Rotation.Forward;
		Ownable.Set( stale.GameObject, null );
		check.True( !stale.SetAim( caller, direction ), "former owner cannot commit a stale direction on an unused camera" );
		check.Near( oldBearing, stale.PhysicalLens().Rotation.Forward, 0.01f, "stale commit preserves the initial bearing" );
		Ownable.Set( stale.GameObject, caller );
		check.True( stale.SetAim( caller, direction ), "the refused call leaves the authorized initial commit available" );
	}
}
