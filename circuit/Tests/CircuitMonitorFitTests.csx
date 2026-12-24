/// <summary>Authored field monitor picture measured from the mounting plane, independent of model pivot.</summary>
public static class CircuitMonitorFitTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		const string id = "display.monitor";
		const string path = "circuit/field/monitor.vmdl";
		check.Equal( path, CircuitField.PathFor( id ), "monitor resolves only to the field asset" );
		check.True( CircuitField.PathFor( "display.missing_monitor_fn" ) is null &&
			!CircuitLooks.Available( "display.missing_monitor_fn" ) && CircuitLooks.Find( "display.missing_monitor_fn" ) is null,
			"unregistered monitors cannot acquire a replacement housing" );
		var body = CircuitLooks.Find( id );
		var model = body?.Model();
		if ( model is null || model.IsError || model.Name != path || body.ModelPath != path || !body.Field )
			return "Monitor fit requires circuit/field/monitor.vmdl";
		check.True( CircuitLooks.Available( id ) && CircuitField.Available( "monitor" ), "field monitor is available" );
		check.Near( new Vector3( 41f, 1.5f, 23.5f ), body.Size, 0.001f, "catalogue width, depth and height" );
		check.Near( new Vector3( 1.5f, 41f, 23.5f ), model.Bounds.Size, 0.001f, "physical monitor dimensions" );
		var surface = new Transform( new Vector3( 53, -22, 37 ), Rotation.From( 14, 68, -20 ) );
		var reference = CircuitLooks.Place( surface, body ).Scale;
		check.Near( Vector3.One, reference, 0.001f, "native monitor scale" );
		check.Equal( 320, CircuitMonitorView.FeedWidth, "standard width" );
		check.Equal( 180, CircuitMonitorView.FeedHeight, "standard height" );
		check.Equal( 768, CircuitMonitorView.DetailWidth, "detail width" );
		check.Equal( 432, CircuitMonitorView.DetailHeight, "detail height" );
		CheckPacing( check );
		foreach ( var factor in new[] { 0.5f, 1f, 2f, 3f } )
		{
			// Existing saves supply their transform directly, bypassing the new placement limit.
			var normal = CircuitLooks.Place( surface, body );
			var pose = factor == 3f
				? new Transform( surface.Position + (normal.Position - surface.Position) * factor, normal.Rotation, normal.Scale * factor )
				: CircuitTvSize.Place( surface, body, factor );
			var face = CircuitMonitorView.Fit( pose, reference, body.Size, model.Bounds.Center );
			var front = pose.PointToWorld( new Vector3( model.Bounds.Maxs.x, model.Bounds.Center.y, model.Bounds.Center.z ) );
			check.Near( surface.Position + surface.Rotation.Forward * (1.5f * factor), front, 0.001f, "glass front from mounting plane" );
			var expected = front + surface.Rotation.Forward * (0.06f * factor) + surface.Rotation.Up * (0.55f * factor);
			check.Near( expected, face.Position, 0.001f, "flatscreen front clearance and rise" );
			check.Near( surface.Rotation.Forward, face.Rotation.Forward, 0.001f, "outward" );
			check.Near( surface.Rotation.Up, face.Rotation.Up, 0.001f, "upright" );
			check.Near( Vector3.One * (7f / 3f * factor), face.Scale, 0.001f, "uniform picture scale" );
			CheckPictures( check, face, factor );
			var distance = CircuitMonitorView.DetailDistance( 120f * factor, pose.Scale, reference );
			check.True( CircuitMonitorView.DetailRange( distance, false ), "equivalent apparent size gets detail" );
		}

		// Unequal base axes and a narrow replica. Fit to the limiting dimension.
		var uneven = new Transform( Vector3.Zero, Rotation.Identity, new Vector3( 0.75f, 1f, 1f ) );
		var fit = CircuitMonitorView.Fit( uneven, new Vector3( 0.25f, 2f, 0.5f ),
			new Vector3( 25, 26, 27 ), new Vector3( 4, -3, 2 ) );
		check.Near( new Vector3( 42.18f, -3f, 3.1f ), fit.Position, 0.001f, "scaled pivot" );
		check.Near( Vector3.One * (7f / 6f), fit.Scale, 0.001f, "narrow fit without stretch" );
		CheckPictures( check, fit, 0.5f );
		check.True( !CircuitMonitorView.DetailRange( CircuitMonitorView.DetailDistance( 200f, uneven.Scale,
			new Vector3( 0.25f, 2f, 0.5f ) ), false ), "height alone cannot promote a narrow picture" );

		var camera = CircuitLooks.Find( "display.camera" );
		var housing = camera?.Model();
		if ( housing is null || housing.IsError || housing.Name != "circuit/field/cctv.vmdl" || !camera.Field )
			return "Monitor optics require the authored field CCTV";
		check.True( CircuitMonitorView.HousingsReady( model, housing ), "authored pair admits video" );
		check.True( !CircuitMonitorView.HousingsReady( null, housing ) && !CircuitMonitorView.HousingsReady( model, null ),
			"both rendered housings are required" );
		check.True( !CircuitMonitorView.HousingsReady( housing, model ) && !CircuitMonitorView.HousingsReady( Model.Plane, housing ) &&
			!CircuitMonitorView.HousingsReady( model, Model.Plane ), "unrelated meshes cannot substitute for either housing" );
		var root = new GameObject( false, "circuit_test_monitor_optics" );
		try
		{
			root.AddComponent<ModelRenderer>().Model = housing;
			var feed = root.AddComponent<CircuitFeedCamera>();
			feed.CatalogId = camera.Id;
			var mounted = CircuitLooks.Place( surface, camera );
			foreach ( var scale in new[] { Vector3.One, new Vector3( 3f, 2f, 0.5f ) } )
			{
				root.WorldTransform = new Transform( mounted.Position, mounted.Rotation, scale );
				var lens = feed.PhysicalLens();
				check.Near( surface.Rotation.Forward, lens.Rotation.Forward, 0.001f, "CCTV local +X optical axis" );
				check.Near( surface.Rotation.Up, lens.Rotation.Up, 0.001f, "CCTV roll" );
				check.Near( mounted.Position + surface.Rotation.Forward * (3.43f * scale.x) + surface.Rotation.Up * (0.4f * scale.z), lens.Position, 0.001f,
					"CCTV physical lens sits in its scaled seat" );
			}
		}
		finally { root.Destroy(); }
		return check.Result();
	}

	static void CheckPacing( CircuitCheck check )
	{
		var eye = Vector3.Forward * 500f;
		check.True( !CircuitMonitorView.Visible( Vector3.Zero, Vector3.Forward, eye, Vector3.Backward ) &&
			CircuitMonitorView.InView( Vector3.Zero, Vector3.Forward, eye, Vector3.Backward, true ), "distance hysteresis" );
		check.True( !CircuitMonitorView.InView( Vector3.Zero, Vector3.Forward, eye * 1.1f, Vector3.Backward, true ), "hard distance" );
		var edge = new Vector3( -0.48f, 0.8773f, 0f ).Normal;
		check.True( !CircuitMonitorView.Visible( Vector3.Zero, Vector3.Forward, Vector3.Forward, edge ) &&
			CircuitMonitorView.InView( Vector3.Zero, Vector3.Forward, Vector3.Forward, edge, true ), "angle hysteresis" );
		check.True( !CircuitMonitorView.InView( Vector3.Zero, Vector3.Backward, Vector3.Forward, edge, true ), "no backface grace" );
		check.True( !CircuitMonitorView.CaptureDue( 0.041, 0, true ) &&
			CircuitMonitorView.CaptureDue( 1.0 / 24.0, 0, true ), "24 Hz detail boundary" );
		check.True( CircuitMonitorView.CaptureStamp( 12, 1, true ) == 12, "discard stalled frame debt" );
		check.True( CircuitMonitorView.CaptureStamp( 1, 12, false ) == 1, "clock reset" );
		foreach ( var rate in new[] { 30, 60, 75, 144 } )
		{
			foreach ( var first in new[] { 0, 1 } )
			{
				var stamp = new[] { -1.0, -1.0 };
				var count = new[] { 0, 0 };
				var previous = -1;
				for ( int frame = 0; frame < rate * 10; frame++ )
				{
					var now = (double)frame / rate;
					var captured = false;
					for ( int index = 0; index < 2; index++ )
					{
						var slot = index == 0 ? first : 1 - first;
						var due = CircuitMonitorView.CaptureDue( now, stamp[slot], slot == 0 );
						var other = CircuitMonitorView.CaptureDue( now, stamp[1 - slot], slot != 0 );
						if ( !CircuitMonitorView.CanCapture( captured, due, previous == slot, other ) ) continue;
						stamp[slot] = CircuitMonitorView.CaptureStamp( now, stamp[slot], slot == 0 );
						count[slot]++;
						previous = slot;
						captured = true;
					}
				}
				var label = $"at {rate} fps, first slot {first}";
				// At 30 updates/s the other ten updates belong to the base picture.
				var target = rate == 30 ? 200 : 240;
				check.True( count[0] >= target - 1 && count[0] <= target, "detail pace " + label );
				check.Equal( 100, count[1], "base pace " + label );
				check.True( count[0] + count[1] <= rate * 10, "one capture per frame " + label );
			}
		}
	}

	static void CheckPictures( CircuitCheck check, Transform fit, float factor )
	{
		foreach ( var detail in new[] { false, true } )
		{
			var picture = CircuitMonitorView.PicturePose( fit, detail );
			var width = detail ? CircuitMonitorView.DetailWidth : CircuitMonitorView.FeedWidth;
			var height = detail ? CircuitMonitorView.DetailHeight : CircuitMonitorView.FeedHeight;
			var label = $"detail={detail}, picture x{factor}";
			check.Near( fit.Position, picture.Position, 0.001f, label + " preserves bezel clearance" );
			check.Near( fit.Rotation.Forward, picture.Rotation.Forward, 0.001f, label + " faces out" );
			check.Near( fit.Rotation.Up, picture.Rotation.Up, 0.001f, label + " keeps roll" );
			check.Near( detail ? fit.Scale * (5f / 12f) : fit.Scale, picture.Scale, 0.001f, label + " scales uniformly" );
			var inches = new Vector3( 0f, width * picture.Scale.y / 20f, height * picture.Scale.z / 20f );
			check.Near( new Vector3( 0f, 112f / 3f, 21f ) * factor, inches, 0.001f, label + " fits the same visible area" );
		}
	}
}
