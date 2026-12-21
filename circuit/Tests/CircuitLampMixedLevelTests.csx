/// <summary>A named Level wire takes precedence over stock signals. Color controls the lens independently.</summary>
public static class CircuitLampMixedLevelTests
{
	static ManualLink Connect( Component source, SignalOutput output, string id, CircuitLamp lamp, GameObject receiver = null )
	{
		var a = new GameObject( source.GameObject, true, "link" ).AddComponent<ManualLink>();
		var b = (receiver ?? new GameObject( lamp.GameObject, true, "link" )).AddComponent<ManualLink>();
		a.Body = b.GameObject;
		b.Body = a.GameObject;
		foreach ( var end in new[] { a, b } )
		{
			end.SignalSource = source;
			end.SignalOutputId = id;
			end.SignalTarget = lamp;
			end.SignalInputId = "Level";
		}
		output.Connections.Add( new SignalConnection { Target = lamp, Input = "Level" } );
		return a;
	}

	static bool Connected( CircuitConstant source, CircuitLamp lamp, ManualLink link )
	{
		if ( !link.IsValid() || !link.Active || !link.Body.IsValid() || link.Body.IsDestroyed ||
			link.GameObject.Parent != source.GameObject || link.Body.Parent != lamp.GameObject ) return false;
		var peer = link.Body.GetComponent<ManualLink>();
		if ( !peer.IsValid() || !peer.Active || peer.Body != link.GameObject ) return false;
		foreach ( var end in new[] { link, peer } )
			if ( end.SignalSource != source || end.SignalTarget != lamp ||
				end.SignalOutputId != "Out" || end.SignalInputId != "Level" ) return false;
		var rows = source.Out.Connections;
		return rows.Count == 1 && rows[0].Target == lamp && rows[0].Input == "Level";
	}

	static void Unplug( CircuitCheck check, CircuitConstant source, ManualLink end )
	{
		var peer = end.Body;
		end.GameObject.DestroyImmediate();
		check.True( source.Out.Connections.Count == 0 && (!peer.IsValid() || peer.IsDestroyed), "stock row and peer retired" );
	}

	static void Expect( CircuitTestRig rig, CircuitCheck check, CircuitLamp lamp, string phase,
		float level, Color tint, bool lit = false, bool indicator = true )
	{
		rig.Run( 4, 0.02f );
		lamp.Show();
		var room = lamp.GameObject.GetComponent<PointLight>( true );
		var lens = lamp.GameObject.GetComponent<ModelRenderer>();
		check.True( lamp.Level == level && lamp.IndicatorActive == indicator && lens.Tint == tint &&
			(!indicator || lamp.Tint == tint), $"{phase} Level={lamp.Level} indicator={lamp.IndicatorActive} lens={lens.Tint}" );
		check.True( lamp.On == lit && lamp.Lit == lit && room.Enabled == (lit && lamp.CastLight), phase + " independent room light" );
	}

	static void Exercise( CircuitTestRig rig, CircuitCheck check, bool nativeFirst, bool removeNamed )
	{
		var tag = (nativeFirst ? "native first" : "named first") + (removeNamed ? ", remove named" : ", remove native");
		var lamp = (CircuitLamp)rig.Spawn( "display.lamp" );
		lamp.GameObject.AddComponent<ModelRenderer>();
		var named = (CircuitConstant)rig.Spawn( "input.constant" );
		var native = (CircuitConstant)rig.Spawn( "input.constant" );
		var color = rig.Spawn( "gate.vector_compose" );
		var quarter = CircuitLamp.Quantise( Color.Lerp( lamp.OffColor, lamp.OnColor, 0.25f ) );
		var high = CircuitLamp.Quantise( lamp.OnColor );
		named.Value = 0.25f;
		rig.Run( 4, 0.02f );
		ManualLink link = null;
		if ( nativeFirst )
		{
			link = Connect( native, native.Out, "Out", lamp );
			native.Value = 1;
			Expect( rig, check, lamp, tag + " native alone", 1, high );
		}
		check.Equal( null, rig.Wire( named, "Out", lamp, "Level" ), tag + " named admission" );
		var wire = lamp.WireInto( "Level" );
		Expect( rig, check, lamp, tag + " named attached", 0.25f, quarter );
		if ( !nativeFirst )
		{
			link = Connect( native, native.Out, "Out", lamp );
			native.Value = 1;
			Expect( rig, check, lamp, tag + " native attached", 0.25f, quarter );
		}

		native.Value = 0;
		check.True( lamp.Level == 0.25f, tag + " no transient overwrite on native zero" );
		Expect( rig, check, lamp, tag + " native zero", 0.25f, quarter );
		check.Equal( null, rig.Wire( color, "Out", lamp, "Color" ), tag + " Color admission" );
		Expect( rig, check, lamp, tag + " wired black", 0.25f, Color.Black );
		rig.Feed( color, "Z", 255.0 );
		named.Value = 0.5f;
		native.Value = 1;
		Expect( rig, check, lamp, tag + " Color masks changed inputs", 0.5f, Color.Blue );
		named.Value = 0.25f;
		if ( !removeNamed )
		{
			lamp.On = true;
			Expect( rig, check, lamp, tag + " room on", 0.25f, Color.Blue, true );
			lamp.CastLight = false;
			Expect( rig, check, lamp, tag + " light suppressed", 0.25f, Color.Blue, true );
			lamp.On = false;
			lamp.CastLight = true;
			Expect( rig, check, lamp, tag + " room off", 0.25f, Color.Blue );
		}
		check.Equal( null, CircuitWiring.Unlink( Connection.Local, lamp, "Color" ), tag + " remove Color" );
		Expect( rig, check, lamp, tag + " named gradient returns", 0.25f, quarter );
		check.True( Connected( native, lamp, link ) && CircuitTestRig.Number( native ) == 1 &&
			wire != null && wire.IsLive && wire.Source == named && lamp.WireInto( "Level" ) == wire, tag + " two live drivers" );

		if ( removeNamed )
		{
			check.Equal( null, CircuitWiring.Unlink( Connection.Local, lamp, "Level" ), tag + " unlink" );
			// No source change or manual delivery between unlink and the normal host ticks.
			Expect( rig, check, lamp, tag + " steady native resumes", 1, high );
			check.True( !lamp.IsWired( "Level" ) && Connected( native, lamp, link ), tag + " native pair preserved" );
			Unplug( check, native, link );
		}
		else
		{
			Unplug( check, native, link );
			check.True( lamp.Level == 0.25f, tag + " no transient overwrite on stock release" );
			Expect( rig, check, lamp, tag + " named stays steady", 0.25f, quarter );
			check.True( lamp.WireInto( "Level" ) == wire && wire.IsLive, tag + " same named wire" );
			check.Equal( null, CircuitWiring.Unlink( Connection.Local, lamp, "Level" ), tag + " unlink" );
		}
		Expect( rig, check, lamp, tag + " all detached", 0, lamp.BulbTint(), false, false );
		check.True( lamp.Wires.Count == 0 && native.Out.Connections.Count == 0, tag + " no rows" );
	}

	// Hydraulic position emits only on change. Nothing resends it after unlink.
	static void CheckPosition( CircuitTestRig rig, CircuitCheck check, bool late, bool wrap = false )
	{
		var hydraulic = rig.Object( "lamp_position" ).AddComponent<LengthConstraintEntity>();
		var lamp = (CircuitLamp)rig.Spawn( "display.lamp" );
		lamp.GameObject.AddComponent<ModelRenderer>();
		var named = (CircuitConstant)rig.Spawn( "input.constant" );
		named.Value = 0.25f;
		GameObject receiver = null;
		if ( late )
		{
			check.Equal( null, rig.Wire( named, "Out", lamp, "Level" ), "override before native attach" );
			// A first delivery can arrive before the sweep reaches its second slice.
			if ( wrap ) receiver = new GameObject( lamp.GameObject, true, "link" );
			for ( int i = 0; i < 9; ++i ) new GameObject( lamp.GameObject, true, "sibling" );
			if ( wrap ) lamp.CheckLevelLink();
		}
		var link = Connect( hydraulic, hydraulic.Position, "Position", lamp, receiver );
		if ( !late )
		{
			rig.Run( 3, 0.02f );
			hydraulic.Position.Emit( hydraulic, 0.55f );
			rig.Run( 2, 0.02f );
			check.True( lamp.Level == 0.55f, "initial hydraulic position" );
			check.Equal( null, rig.Wire( named, "Out", lamp, "Level" ), "override position" );
		}
		hydraulic.Position.Emit( hydraulic, 0.8f );
		rig.Run( 2, 0.02f );
		check.True( lamp.Level == 0.25f, "named level masks new position" );
		check.Equal( null, CircuitWiring.Unlink( Connection.Local, lamp, "Level" ), "release position" );
		check.True( lamp.Level == 0.8f && link.IsValid() && hydraulic.Position.Connections.Count == 1,
			$"restore position late={late} wrap={wrap}, got {lamp.Level}" );
		Expect( rig, check, lamp, "settled position", 0.8f, CircuitLamp.Quantise( Color.Lerp( lamp.OffColor, lamp.OnColor, 0.8f ) ) );
	}

	public static string Run()
	{
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		try
		{
			CheckPosition( rig, check, false );
			CheckPosition( rig, check, true );
			CheckPosition( rig, check, true, true );
			foreach ( var nativeFirst in new[] { true, false } )
			{
				Exercise( rig, check, nativeFirst, true );
				Exercise( rig, check, nativeFirst, false );
			}
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}
}
