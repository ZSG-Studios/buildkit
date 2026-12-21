/// <summary>A stock connection at steady zero can arrive without a Level event.</summary>
public static class CircuitLampNativeLevelTests
{
	static ManualLink Connect( CircuitConstant source, CircuitLamp lamp )
	{
		var a = new GameObject( source.GameObject, true, "link" ).AddComponent<ManualLink>();
		var b = new GameObject( lamp.GameObject, true, "link" ).AddComponent<ManualLink>();
		a.Body = b.GameObject;
		b.Body = a.GameObject;
		foreach ( var end in new[] { a, b } )
		{
			end.SignalSource = source;
			end.SignalOutputId = "Out";
			end.SignalTarget = lamp;
			end.SignalInputId = "Level";
		}
		source.Out.Connections.Add( new SignalConnection { Target = lamp, Input = "Level" } );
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
		return rows.Count == 1 && rows[0].Target == lamp && rows[0].Input == "Level" && lamp.Wires.Count == 0;
	}

	static void Observe( CircuitTestRig rig, CircuitCheck check, CircuitLamp lamp, string phase, bool connected, float level )
	{
		rig.Run( 4, 0.02f );
		lamp.Show();
		var room = lamp.GameObject.GetComponent<PointLight>( true );
		var lens = lamp.GameObject.GetComponent<ModelRenderer>();
		var tint = CircuitLamp.Quantise( level == 0 ? lamp.OffColor : lamp.OnColor );
		check.True( lamp.Level == level && lamp.IndicatorActive == connected &&
			(!connected || lamp.Tint == tint) && lens.Tint == (connected ? tint : lamp.BulbTint()),
			$"{phase} Level={lamp.Level} indicator={lamp.IndicatorActive} tint={lamp.Tint} lens={lens.Tint}" );
		check.True( !lamp.On && !lamp.Lit && !room.Enabled, phase + " leaves room dark" );
	}

	static void Swap( CircuitTestRig rig, CircuitCheck check, bool deliverHigh )
	{
		var phase = deliverHigh ? "same-step delivered high" : "same-step silent zero";
		var lamp = (CircuitLamp)rig.Spawn( "display.lamp" );
		lamp.GameObject.AddComponent<ModelRenderer>();
		var source = (CircuitConstant)rig.Spawn( "input.constant" );
		rig.Run( 4, 0.02f );
		var old = Connect( source, lamp );
		// Both readings saturate the on colour. A previous 2 cannot masquerade as a delivered 1.
		source.Value = deliverHigh ? 2 : 1;
		Observe( rig, check, lamp, phase + " before deletion", true, source.Value );
		check.True( Connected( source, lamp, old ), phase + " original pair" );
		var peer = old.Body;
		var root = source.GameObject;
		root.DestroyImmediate();
		// No intervening step, evaluation or explicit release on the lamp.
		var next = (CircuitConstant)rig.Spawn( "input.constant" );
		var fresh = Connect( next, lamp );
		if ( deliverHigh )
		{
			next.Value = 1;
			check.True( lamp.Level == 1, phase + " delivered before sweep" );
		}
		Observe( rig, check, lamp, phase, true, deliverHigh ? 1 : 0 );
		check.True( !root.IsValid() && (!peer.IsValid() || peer.IsDestroyed) &&
			Connected( next, lamp, fresh ) && CircuitTestRig.Number( next ) == (deliverHigh ? 1 : 0),
			phase + " only the replacement pair remains" );
	}

	public static string Run()
	{
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		try
		{
			var source = (CircuitConstant)rig.Spawn( "input.constant" );
			var lamp = (CircuitLamp)rig.Spawn( "display.lamp" );
			lamp.GameObject.AddComponent<ModelRenderer>();
			// Let the initial native check finish before the stock pair exists.
			Observe( rig, check, lamp, "idle", false, 0 );
			check.True( source.Value == 0 && CircuitTestRig.Number( source ) == 0 &&
				source.Out.Connections.Count == 0, "untouched zero source" );
			var first = Connect( source, lamp );
			Observe( rig, check, lamp, "fresh silent zero", true, 0 );
			check.True( Connected( source, lamp, first ), "first native row and reciprocal ends" );
			source.Value = 1;
			Observe( rig, check, lamp, "powered", true, 1 );
			source.Value = 0;
			Observe( rig, check, lamp, "wired return to zero", true, 0 );

			// Stock OnDestroy owns the row and the other end. Never clear the row by hand.
			var oldPeer = first.Body;
			first.GameObject.DestroyImmediate();
			Observe( rig, check, lamp, "unplugged zero", false, 0 );
			check.True( source.Out.Connections.Count == 0 && (!oldPeer.IsValid() || oldPeer.IsDestroyed),
				"unplug removes the row and retires the lamp end" );
			var second = Connect( source, lamp );
			Observe( rig, check, lamp, "silent zero reconnected", true, 0 );
			source.Value = 1;
			Observe( rig, check, lamp, "powered before removal", true, 1 );
			check.True( Connected( source, lamp, second ), "second pair still intact at deletion" );
			var peer = second.Body;
			var root = source.GameObject;
			root.DestroyImmediate();
			Observe( rig, check, lamp, "powered source removed", false, 0 );
			check.True( !root.IsValid() && (!peer.IsValid() || peer.IsDestroyed), "source and reciprocal end retired" );
			var replacement = (CircuitConstant)rig.Spawn( "input.constant" );
			rig.Run( 4, 0.02f );
			var third = Connect( replacement, lamp );
			Observe( rig, check, lamp, "fresh zero after powered deletion", true, 0 );
			check.True( Connected( replacement, lamp, third ) && CircuitTestRig.Number( replacement ) == 0,
				"replacement drives zero without inheriting the deleted source value" );
			Swap( rig, check, false );
			Swap( rig, check, true );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}
}
