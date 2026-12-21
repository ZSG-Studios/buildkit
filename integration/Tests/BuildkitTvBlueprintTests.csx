/// <summary>Round-trip a resized TV, its camera and its wired power setting through Blueprint.</summary>
public static class BuildkitTvBlueprintTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -2 );
		try
		{
			const float factor = 1.75f;
			var surface = new Transform( rig.Base + new Vector3( 128, 0, 0 ), Rotation.Identity );
			var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
			{
				Caller = rig.Caller, Entry = "display.monitor", Surface = surface, TvScale = factor
			} );
			var go = result.Object;
			if ( go.IsValid() ) rig.Track( new[] { go } );
			check.True( result.Ok && go.IsValid(), "TV placement " + result.Reason );
			if ( !result.Ok || !go.IsValid() ) return check.Result();
			go.Name = "bk_tv_screen";
			Ownable.Set( go, rig.Caller );
			go.Enabled = true;
			var tv = go.GetComponent<CircuitMonitor>();
			var look = CircuitLooks.Find( "display.monitor" );
			var expected = new Vector3( look.Size.y, look.Size.x, look.Size.z ) * factor;
			check.True( tv.IsValid() && Sized( go, expected ), "placed screen and collider use all three scaled dimensions" );
			if ( !tv.IsValid() ) return check.Result();
			var box = go.GetComponent<BoxCollider>();
			if ( !box.IsValid() ) return check.Result();
			var back = go.WorldTransform.PointToWorld( box.Center - Vector3.Forward * (box.Scale.x * 0.5f) );
			check.True( (back - surface.Position).Length < 0.02f, "back of resized TV sits on the requested surface" );
			var scale = go.WorldScale;
			var camera = (CircuitFeedCamera)rig.Circuit( "display.camera", Vector3.Zero, "bk_tv_camera" );
			camera.AimOffset = Rotation.FromYaw( 32f );
			camera.WireLabel = "North camera";
			var power = (CircuitConstant)rig.Circuit( "input.constant", new Vector3( 0, 96, 0 ), "bk_tv_power" );
			power.Message = "TV standby";
			power.Value = 0;
			check.Equal( null, rig.Wire( camera, "Camera", tv, "Camera" ), "camera to TV" );
			check.Equal( null, rig.Wire( power, "Out", camera, "Off" ), "camera standby switch" );
			CircuitSystem.Step( 0 );
			check.True( Live( tv, camera, rig.Caller ), "original shows the selected camera" );

			var text = rig.Copy( go );
			check.True( text is not null && rig.LastCount == 3, "connected TV copy " + rig.LastReason );
			if ( text is null || rig.LastCount != 3 ) return check.Result();
			var cleared = BlueprintHost.Hooks().Clear( rig.Caller );
			check.True( !cleared.Refused, "clear the original held clip" );
			if ( cleared.Refused ) return check.Result();
			var refusal = rig.Upload( text, BlueprintPolicy.Current().ChunkChars );
			check.Equal( null, refusal, "upload serialized TV clip" );
			if ( refusal is not null ) return check.Result();
			var roots = rig.Paste( new Vector3( 0, 0, 500 ) );
			rig.Track( roots );
			var copy = BuildkitRig.CircuitOn( roots, "bk_tv_screen" ) as CircuitMonitor;
			var feed = BuildkitRig.CircuitOn( roots, "bk_tv_camera" ) as CircuitFeedCamera;
			var control = BuildkitRig.CircuitOn( roots, "bk_tv_power" ) as CircuitConstant;
			check.True( roots.Count == 3 && copy.IsValid() && feed.IsValid() && control.IsValid(), "restore three parts " + rig.LastReason );
			if ( !copy.IsValid() || !feed.IsValid() || !control.IsValid() ) return check.Result();
			check.True( copy != tv && feed != camera && control != power && copy.Owner == rig.Caller &&
				feed.Owner == rig.Caller && copy.CatalogId == "display.monitor", "distinct owned monitor and camera" );
			check.True( (copy.WorldScale - scale).Length < 0.001f && Sized( copy.GameObject, expected ) &&
				Math.Abs( CircuitTvSize.Read( copy ) - factor ) < 0.001f,
				"paste preserves the resized transform, visible model and matching collision" );
			check.True( control.Message == "TV standby" && control.Value == 0 && feed.WireInto( "Off" )?.Source == control &&
				copy.WireInto( "Camera" )?.Source == feed && Live( copy, feed, rig.Caller ), "settings and both wires remap" );

			check.True( feed.WireLabel == "North camera" && feed.WireUUID != camera.WireUUID &&
				(feed.AimOffset.Forward - camera.AimOffset.Forward).Length < 0.001f,
				"pasted camera retains label and aim with a fresh UUID" );
			var placedRotation = feed.WorldRotation;
			feed.WorldRotation = Rotation.FromYaw( 70f ) * placedRotation;
			check.True( (feed.PhysicalLens().Rotation.Forward - feed.WorldRotation * camera.AimOffset.Forward).Length < 0.001f,
				"aim follows the pasted housing when rotated" );
			feed.WorldRotation = placedRotation;
			power.Value = 1;
			CircuitSystem.Step( 0 );
			check.True( tv.FeedId == Guid.Empty && Live( copy, feed, rig.Caller ), "original switch affects only original" );
			power.Value = 0;
			control.Value = 1;
			CircuitSystem.Step( 0 );
			check.True( copy.FeedId == Guid.Empty && Live( tv, camera, rig.Caller ), "copied switch affects only copy" );
			control.Value = 0;
			CircuitSystem.Step( 0 );
			check.True( Live( copy, feed, rig.Caller ) && Sized( copy.GameObject, expected ), "resized copy recovers its feed" );
		}
		finally
		{
			rig.Clean();
		}
		return check.Result();
	}

	static bool Live( CircuitMonitor tv, CircuitFeedCamera camera, Connection viewer ) =>
		camera.Broadcasting && tv.FeedId == camera.GameObject.Id && tv.ViewFor( viewer ) == camera;

	static bool Sized( GameObject go, Vector3 expected )
	{
		var box = go.GetComponent<BoxCollider>();
		var renderer = go.GetComponent<ModelRenderer>();
		if ( !box.IsValid() || !box.Enabled || !renderer.IsValid() || !renderer.Enabled ||
			renderer.Model is null || renderer.Model.IsError ) return false;
		var bounds = renderer.Model.Bounds;
		return (box.Scale * go.WorldScale - expected).Length < 0.02f &&
			(bounds.Size * go.WorldScale - expected).Length < 0.02f &&
			((box.Center - bounds.Center) * go.WorldScale).Length < 0.02f;
	}
}
