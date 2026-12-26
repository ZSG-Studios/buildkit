public static class CircuitEditSafetyTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var caller = Connection.Local;
		try
		{
			var source = (CircuitButton)rig.Spawn( "input.button" );
			var result = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = caller, Entry = "gate.and",
				Surface = new Transform( new Vector3( -4800, 3010, 7500 ), Rotation.Identity ) } );
			if ( !result.Ok ) return "gate placement failed";
			var root = rig.Keep( result.Object );
			Ownable.Set( root, caller );
			root.Enabled = true;
			var part = root.GetComponent<CircuitAndGate>();
			var sink = rig.Spawn( "gate.not" );
			var other = rig.Spawn( "gate.not" );
			check.Equal( null, rig.Wire( source, "Out", part, "A" ), "incoming" );
			check.Equal( null, rig.Wire( part, "Out", sink, "A" ), "outgoing" );
			check.Equal( null, rig.Wire( source, "Out", other, "A" ), "unrelated" );
			var input = part.WireInto( "A" );
			var output = sink.WireInto( "A" );
			var unrelated = other.WireInto( "A" );
			var edit = new CircuitEditRequest { Caller = caller, Target = part, Entry = "gate.or", Scale = 1,
				Hooks = new CircuitPlaceHooks { Apply = (target, settings) => { } } };
			check.Equal( "circuit.refuse.confirm_change", CircuitEdit.Apply( edit ), "host preview" );
			var extra = rig.Spawn( "gate.not" );
			check.Equal( null, rig.Wire( part, "Out", extra, "A" ), "new outgoing wire after preview" );
			edit.Confirmed = true;
			check.Equal( "circuit.refuse.confirm_change", CircuitEdit.Apply( edit ), "stale fanout rejected" );
			root.WorldPosition += Vector3.Up;
			check.Equal( "circuit.refuse.confirm_change", CircuitEdit.Apply( edit ), "moved body rejected" );
			check.True( part.Active && part.WireInto( "A" ) == input && sink.WireInto( "A" ) == output &&
				extra.IsWired( "A" ) && other.WireInto( "A" ) == unrelated, "no partial teardown on stale changes" );
			var signature = CircuitNativeReset.Signature( part );
			check.True( !string.IsNullOrEmpty( signature ), "grouped data wires can be reset" );
			check.True( CircuitNativeReset.Commit( part, null, signature ) is not null, "missing caller refused" );
			check.Equal( null, rig.Wire( source, "Out", part, "B" ), "new incoming wire" );
			check.Equal( "circuit.refuse.confirm_change", CircuitNativeReset.Commit( part, caller, signature ), "incoming mismatch" );
			check.True( part.IsWired( "B" ) && extra.IsWired( "A" ), "no partial reset" );
			var sameEnds = CircuitNativeReset.Signature( part );
			check.Equal( null, CircuitWiring.Unlink( caller, part, "B" ), "remove B" );
			check.Equal( null, rig.Wire( source, "Out", part, "B" ), "recreate identical endpoints" );
			check.Equal( "circuit.refuse.confirm_change", CircuitNativeReset.Commit( part, caller, sameEnds ), "new incoming identity" );
			sameEnds = CircuitNativeReset.Signature( part );
			check.Equal( null, CircuitWiring.Unlink( caller, extra, "A" ), "remove extra" );
			check.Equal( null, rig.Wire( part, "Out", extra, "A" ), "recreate identical fanout" );
			check.Equal( "circuit.refuse.confirm_change", CircuitNativeReset.Commit( part, caller, sameEnds ), "new outgoing identity" );
			check.True( part.IsWired( "B" ) && extra.IsWired( "A" ), "replaced wires retained" );
			check.Equal( null, CircuitNativeReset.Commit( part, caller, CircuitNativeReset.Signature( part ) ), "fresh reset" );
			check.True( part.Wires.Count == 0 && !sink.IsWired( "A" ) && !extra.IsWired( "A" ) &&
				other.WireInto( "A" ) == unrelated, "all and only incident data wires removed" );
			CheckNative( check, rig, caller );
			CheckSandboxWires( check, rig, caller );
			CheckRetiringGroup( check, rig, caller );
			CheckMixedUndo( check, rig, caller );
		}
		finally
		{
			CircuitNativeResetPreview.Cancel( caller );
			rig.Dispose();
		}
		return check.Result();
	}

	static void CheckRetiringGroup( CircuitCheck check, CircuitTestRig rig, Connection caller )
	{
		var source = rig.Spawn( "chip" );
		var target = rig.Spawn( "gate.negate" );
		var a = new GameObject( source.GameObject, true, CircuitGrouping.ObjectName );
		var b = new GameObject( target.GameObject, true, CircuitGrouping.ObjectName );
		a.Tags.Add( CircuitGrouping.Tag );
		b.Tags.Add( CircuitGrouping.Tag );
		var left = a.AddComponent<ManualLink>();
		var right = b.AddComponent<ManualLink>();
		left.Body = b;
		right.Body = a;
		CircuitGrouping.Stamp( left, right );
		CircuitGrouping.Stamp( right, left );
		Ownable.Set( a, caller );
		Ownable.Set( b, caller );
		a.Destroy();
		check.True( a.IsDestroyed && b.IsValid(), "one group end is pending destruction" );
		check.Equal( null, CircuitNativeReset.Preflight( source, caller ), "retiring data group child " + new CircuitNativeResetPairs().Inspect( source, caller ) );
		check.Equal( null, CircuitNativeReset.Preflight( target, caller ), "surviving data group partner " + new CircuitNativeResetPairs().Inspect( target, caller ) );
		right.SignalTarget = target;
		right.SignalInputId = "A";
		check.Equal( "circuit.refuse.native_links", CircuitNativeReset.Preflight( target, caller ), "group tag cannot hide native stamp" );
	}

	static ManualLink Pair( CircuitComponent from, Component to, string input )
	{
		var a = new GameObject( from.GameObject, true, "link" ).AddComponent<ManualLink>();
		var b = new GameObject( to.GameObject, true, "link" ).AddComponent<ManualLink>();
		a.Body = b.GameObject;
		b.Body = a.GameObject;
		foreach ( var end in new[] { a, b } )
		{
			end.SignalSource = from;
			end.SignalTarget = to;
			end.SignalOutputId = "Out";
			end.SignalInputId = input;
		}
		return a;
	}

	static void CheckMixedUndo( CircuitCheck check, CircuitTestRig rig, Connection caller )
	{
		var drive = (CircuitNotGate)rig.Spawn( "gate.not" );
		var target = (CircuitAndGate)rig.Spawn( "gate.and" );
		var sibling = rig.Object( "circuit_test_keep_light" ).AddComponent<PointLightEntity>();
		var light = rig.Object( "circuit_test_reset_light" ).AddComponent<PointLightEntity>();
		var data = CircuitWiring.Link( new CircuitLinkRequest { Caller = caller, Source = drive, Output = "Out",
			Target = target, Input = "B", Group = 12187 } );
		check.True( data.Ok && data.Object.IsValid(), "data wire with its own undo group" );
		if ( !data.Ok || !data.Object.IsValid() ) return;
		var incoming = Pair( drive, target, "A" );
		var outgoing = Pair( target, light, "On" );
		var unrelated = Pair( drive, sibling, "On" );
		drive.Out.Connections.Add( new SignalConnection { Target = target, Input = "A" } );
		drive.Out.Connections.Add( new SignalConnection { Target = sibling, Input = "On" } );
		target.Out.Connections.Add( new SignalConnection { Target = light, Input = "On" } );
		CircuitSystem.Step( 0 );
		drive.Out.Emit( drive, true );
		target.Out.Emit( target, true );
		check.True( target.Input( "A" ).IsOn && target.IsWired( "B" ) && light.On && sibling.On, "mixed setup" );
		var signature = CircuitNativeReset.Signature( target );
		check.True( !string.IsNullOrEmpty( signature ), "paired inspection " + new CircuitNativeResetPairs().Inspect( target, caller ) );
		var partner = outgoing.Body.GetComponent<ManualLink>( true );
		partner.SignalInputId = "Else";
		check.True( CircuitNativeReset.Commit( target, caller, signature ) is not null && incoming.IsValid() &&
			target.IsWired( "B" ) && light.On && target.Input( "A" ).IsOn, "bad second stamp preserves whole set" );
		partner.SignalInputId = "On";
		check.Equal( null, CircuitNativeReset.Commit( target, caller, signature ), "mixed paired reset" );
		check.True( !target.Input( "A" ).IsOn && !target.IsWired( "B" ) && !light.On && target.Out.Connections.Count == 0 &&
			drive.Out.Connections.Count == 1 && drive.Out.Connections[0].Target == sibling, "synchronous disconnect" );
		var replacement = rig.Spawn( "gate.not" );
		check.Equal( null, rig.Wire( replacement, "Out", target, "B" ), "replacement wire" );
		CircuitSystem.State().UndoTokens.Undone( new UndoEvent { Objects = new List<GameObject> { data.Object } } );
		if ( data.Object.IsValid() ) data.Object.DestroyImmediate();
		check.True( target.WireInto( "B" )?.Source == replacement && unrelated.IsValid() && unrelated.Body.IsValid(),
			"stale grouped undo preserves replacement and sibling" );
		drive.Out.Emit( drive, false );
		check.True( !sibling.On, "unrelated native low" );
		drive.Out.Emit( drive, true );
		target.Out.Emit( target, true );
		check.True( sibling.On && !target.Input( "A" ).IsOn && !light.On, "only unrelated native high" );
	}

	// Wires to and from Sandbox's own parts are listed and cut with the rest, and another part's stay.
	static void CheckSandboxWires( CircuitCheck check, CircuitTestRig rig, Connection caller )
	{
		var part = rig.Spawn( "gate.and" );
		var other = rig.Spawn( "gate.not" );
		var first = rig.Object( "sandbox_button" );
		var second = rig.Object( "sandbox_button_two" );
		var lamp = rig.Object( "sandbox_light" );
		var one = first.AddComponent<ButtonEntity>();
		var two = second.AddComponent<ButtonEntity>();
		var light = lamp.AddComponent<PointLightEntity>();
		foreach ( var go in new[] { part.GameObject, other.GameObject, first, second, lamp } ) Ownable.Set( go, caller );
		check.Equal( null, CircuitSandboxWire.ConnectButton( one, part, "A", out var pressed ), "button to part" );
		check.Equal( null, CircuitSandboxWire.ConnectButton( two, part, "A", out var pressedToo ), "second button to the same input" );
		check.Equal( null, CircuitSandboxWire.Connect( part, "Out", light, "Toggle", out var lit ), "part to light" );
		check.Equal( null, CircuitSandboxWire.Connect( other, "Out", light, "Toggle", out var kept ), "another part to the light" );
		CircuitSystem.Step( 0 );
		check.Equal( null, new CircuitNativeResetPairs().Inspect( part, caller ), "bridge and receiver are known" );
		check.Equal( null, new CircuitNativeResetPairs().Inspect( other, caller ), "seen from the other part too" );

		var loss = new CircuitEditLoss();
		check.Equal( null, CircuitNativeReset.Preview( part, caller, out var signature, loss ), "preview" );
		var rows = loss.Text() ?? "";
		check.True( rows.Split( '\n' ).Length == 3 && rows.Contains( $"[{first.Id}].Pressed → gate.and [{part.GameObject.Id}].A" ) &&
			rows.Contains( $"[{second.Id}].Pressed" ) && rows.Contains( $"gate.and [{part.GameObject.Id}].Out → PointLight [{lamp.Id}].Toggle" ),
			"the list names the wired ports: " + rows );
		check.Equal( null, CircuitNativeReset.Commit( part, caller, signature ), "reset" );
		check.True( !pressed.IsValid() && !pressedToo.IsValid() && !lit.IsValid(), "all three links are cut" );
		check.True( one.Pressed.Connections.Count == 0 && two.Pressed.Connections.Count == 0 &&
			part.GameObject.GetComponents<CircuitWireBridge>().All( x => x.Out.Connections.Count == 0 ), "no signal rows left" );
		check.True( kept.IsValid() && other.GameObject.GetComponents<CircuitWireBridge>().Any( x => x.Out.Connections.Count == 1 ),
			"the other part's wire stays" );
	}

	static void CheckNative( CircuitCheck check, CircuitTestRig rig, Connection caller )
	{
		var source = (CircuitButton)rig.Spawn( "input.button" );
		var target = rig.Spawn( "gate.not" );
		var a = new GameObject( source.GameObject, true, "native_source" ).AddComponent<ManualLink>();
		var b = new GameObject( target.GameObject, true, "native_target" ).AddComponent<ManualLink>();
		a.Body = b.GameObject;
		b.Body = a.GameObject;
		a.SignalSource = source;
		a.SignalOutputId = "Out";
		a.SignalTarget = target;
		a.SignalInputId = "A";
		check.Equal( "circuit.refuse.native_links", CircuitNativeReset.Preflight( source, caller ), "outgoing stamp" );
		check.Equal( "circuit.refuse.native_links", CircuitNativeReset.Preflight( target, caller ), "incoming partner stamp" );
		check.True( CircuitNativeReset.Signature( target ) is null && a.Body == b.GameObject && b.Body == a.GameObject,
			"refusal preserves both native ends" );

		CircuitGrouping.Stamp( a, b );
		CircuitGrouping.Stamp( b, a );
		source.Out.Connections.Add( new SignalConnection { Target = target, Input = "A" } );
		check.Equal( "circuit.refuse.native_links", CircuitNativeReset.Preflight( target, caller ), "unstamped native input across group" );
		check.Equal( 1, source.Out.Connections.Count, "native connection preserved" );
		var chip = (CircuitChipComponent)rig.Spawn( "chip" );
		chip.Out8.Connections.Add( new SignalConnection { Target = target, Input = "A" } );
		check.Equal( "circuit.refuse.native_links", CircuitNativeReset.Preflight( chip, caller ), "unused numbered output" );
	}
}
