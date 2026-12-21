public static class CircuitLightLifecycleTests
{
	public static string Run()
	{
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		var caps = CircuitHost.Limits();
		var rate = caps.IndicatorUpdatesPerSecond;
		try
		{
			caps.IndicatorUpdatesPerSecond = 0;
			var lamp = (CircuitLamp)rig.Spawn( "display.lamp" );
			var lens = lamp.GameObject.AddComponent<ModelRenderer>();
			var room = lamp.GameObject.GetComponent<PointLight>( true );
			var zero = (CircuitConstant)rig.Spawn( "input.constant" );
			var rgb = rig.Spawn( "gate.vector_compose" );
			check.True( rig.Wire( zero, "Out", lamp, "Level" ) is null, "zero level wire" );
			lamp.Show();
			check.True( !room.Enabled && lamp.IndicatorActive && lens.Tint == CircuitLamp.Quantise( lamp.OffColor ), "zero still drives gradient" );
			check.True( rig.Wire( rgb, "Out", lamp, "Color" ) is null, "zero RGB wire" );
			lamp.Show();
			check.True( lens.Tint == Color.Black && lamp.IndicatorActive, "black overrides gradient" );
			lamp.On = true;
			rig.Feed( rgb, "X", 255.0 );
			lamp.Show();
			check.True( room.Enabled && lens.Tint == Color.Red, "native On with RGB" );
			lamp.CastLight = false;
			lamp.Show();
			check.True( !room.Enabled && lens.Tint == Color.Red && lamp.IsWired( "Level" ), "indicator only" );
			lamp.On = false;
			lamp.CastLight = true;
			CircuitWiring.Unlink( Connection.Local, lamp, "Color" );
			lamp.Show();
			check.True( !room.Enabled && lens.Tint == CircuitLamp.Quantise( lamp.OffColor ), "gradient resumes" );
			CircuitWiring.Unlink( Connection.Local, lamp, "Level" );
			lamp.Show();
			check.True( !lamp.IndicatorActive && lens.Tint == lamp.BulbTint(), "last input removed" );
			// Begin the stock sequence on a new host tick after the four previous edits.
			rig.Run( 1, 0.02f );
			var link = new GameObject( lamp.GameObject, true, "link" ).AddComponent<ManualLink>();
			link.SignalSource = zero;
			link.SignalTarget = lamp;
			link.SignalOutputId = "Out";
			link.SignalInputId = "Level";
			lamp.Level = 0;
			rig.Run( 1, 0.02f );
			lamp.Show();
			check.True( lamp.IndicatorActive && lens.Tint == CircuitLamp.Quantise( lamp.OffColor ), $"stock zero active={lamp.IndicatorActive} tint={lens.Tint} scheduled={lamp.ShowingTint}" );
			link.GameObject.DestroyImmediate();
			lamp.Level = 0;
			rig.Run( 1, 0.02f );
			lamp.Show();
			check.True( !lamp.IndicatorActive && !room.Enabled && lens.Tint == lamp.BulbTint(), "stock release" );
		}
		finally
		{
			caps.IndicatorUpdatesPerSecond = rate;
			rig.Dispose();
		}
		return check.Result();
	}
}
