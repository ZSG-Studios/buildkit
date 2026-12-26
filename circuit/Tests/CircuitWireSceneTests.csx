/// <summary>Wires and cables are worked out once, follow what moves and leave everything else alone.</summary>
public static class CircuitWireSceneTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		if ( !scene.Camera.IsValid() ) return "A playing camera is required";
		var rig = new CircuitTestRig();
		var state = CircuitWireRegistry.State();
		var segments = state.CableSegments;
		var pretend = 0;
		try
		{
			var origin = scene.Camera.WorldPosition + Vector3.Up * 500;
			var source = rig.Spawn( "gate.add", origin );
			var other = rig.Spawn( "gate.add", origin + Vector3.Right * 60 );
			var target = rig.Spawn( "gate.add", origin + Vector3.Forward * 60 );
			var support = rig.Object( "wire_test_support", origin + Vector3.Up * 40 );
			if ( !Link( rig, source, target, "A", 12210, 3 ) || !Link( rig, other, target, "B", 12211, 0 ) ) return "could not link";
			var wires = CircuitWireScene.Ensure( scene );
			check.True( CircuitWireScene.Ensure( scene ) == wires, "one per scene" );

			Settle( wires );
			var strands = wires.StrandsOf( target.GameObject );
			if ( strands.Count != 2 ) return "expected two thin wires, got " + strands.Count;
			var a = strands.First( x => x.Source.Object == source.GameObject );
			check.Equal( 3, a.Paint, "a wire keeps its paint" );
			check.True( Ends( a, source, target ), "a wire joins both parts" );
			wires.DrawThin();
			check.Equal( 0, wires.ThinChanged, "nothing is worked out again while nothing moves" );
			source.WorldPosition += Vector3.Up * 12;
			wires.DrawThin();
			check.True( wires.ThinChanged == 1 && Ends( a, source, target ), "only the moved part's wire follows it" );
			check.True( a.Lot.Lines[3].Any( x => x.Start == a.Points[0] && x.End == a.Points[1] ), "the drawn line moved too" );

			// Automatic wires take the colour of what the output carries, and are redone only when that changes.
			var b = strands.First( x => x.Source.Object == other.GameObject );
			var number = CircuitWireColour.Tone( 0, CircuitType.Number );
			check.True( a.Tone == 3 && b.Tone == number, "a painted wire has its paint, an Automatic one its value's colour" );
			check.Equal( 1, b.Lot.Lines[number].Count( x => x.Start == b.Points[0] && x.End == b.Points[1] ), "it is drawn in that colour" );
			var outlet = other.Ports.FindOutput( "Out" );
			outlet.Bind( CircuitType.String, false );
			Recolour( wires );
			var text = CircuitWireColour.Tone( 0, CircuitType.String );
			check.True( b.Tone == text && b.Lot.Lines[text].Any( x => x.Start == b.Points[0] ) &&
				!b.Lot.Lines[number].Any( x => x.Start == b.Points[0] ), "another kind of value recolours its wire" );
			check.True( wires.StrandsOf( target.GameObject ).Contains( b ) && a.Tone == 3, "without building the wires again" );
			outlet.Bind( CircuitType.Number, false );
			Recolour( wires );
			check.Equal( number, b.Tone, "and back" );
			CheckVarying( check, rig, wires );

			var route = new CircuitRoute { Width = 0.4f };
			route.Points.Add( new CircuitBend { Anchor = support, Offset = Vector3.Up * 5 } );
			check.True( CircuitCableView.SetRoute( target, "A", CircuitCableView.Snapshot( target ), route ), "bend A" );
			Settle( wires );
			var bent = wires.StrandsOf( target.GameObject ).FirstOrDefault( x => x.Route is not null );
			if ( bent is null || bent.Points.Count != 3 ) return "expected a bent thin wire";
			check.Near( support.WorldPosition + Vector3.Up * 5, bent.Points[1], 0.01f, "the bend is on its support" );
			support.WorldPosition += Vector3.Right * 9;
			support.WorldRotation = Rotation.FromRoll( 90 );
			wires.DrawThin();
			check.Near( support.WorldTransform.PointToWorld( Vector3.Up * 5 ), bent.Points[1], 0.01f, "the bend follows its support" );

			check.True( Visible( target, true ), "show the cable" );
			wires.DrawCables();
			var view = target.GameObject.GetComponent<CircuitCableView>();
			check.True( wires.HasCables( view ) && state.CableSegments == segments + 2, "both cable pieces are drawn" );
			Settle( wires );
			var both = wires.StrandsOf( target.GameObject );
			check.True( both.Count == 2 && both.Count( x => x.Batch is not null ) == 1, "a cable is not drawn as a thin wire as well" );
			var cable = both.First( x => x.Batch is not null );
			check.True( cable.Batch.Object.IsValid() && cable.Batch.Object.RenderingEnabled, "one line object draws it" );
			wires.DrawCables();
			check.Equal( 0, wires.CableChanged, "a still cable is left alone" );
			target.WorldPosition += Vector3.Up * 7;
			wires.DrawCables();
			check.True( wires.CableChanged >= 1 && Ends( cable, source, target ), "a cable follows its part" );

			check.True( Visible( target, false ), "hide the cable" );
			wires.DrawCables();
			check.True( !wires.HasCables( view ) && state.CableSegments == segments, "hiding frees its pieces" );

			// Over the limit it is left out whole and shows as a thin wire instead.
			pretend = CircuitWireScene.MaxCableSegments - 1 - state.CableSegments;
			state.CableSegments += pretend;
			check.True( Visible( target, true ), "show it over the limit" );
			wires.DrawCables();
			Settle( wires );
			check.True( !wires.HasCables( view ) && wires.StrandsOf( target.GameObject ).Count( x => x.Lot is not null ) == 2, "over the limit both are thin wires" );
			state.CableSegments -= pretend;
			pretend = 0;
			Settle( wires );
			for ( var i = 0; i <= state.Views.Count; i++ ) wires.DrawCables();
			check.True( wires.HasCables( view ), "it comes back once there is room" );

			target.GameObject.DestroyImmediate();
			wires.DrawCables();
			Settle( wires );
			check.True( state.CableSegments == segments && wires.StrandsOf( target.GameObject ).Count == 0, "a removed part leaves nothing drawn" );
		}
		finally
		{
			state.CableSegments -= pretend;
			rig.Dispose();
		}
		return check.Result();
	}

	// What an If passes on can change kind at any time, so its wires are looked at every frame: one draw is enough.
	static void CheckVarying( CircuitCheck check, CircuitTestRig rig, CircuitWireScene wires )
	{
		var gate = rig.Spawn( "gate.if", new Vector3( 0, 80, 600 ) );
		var end = rig.Spawn( "gate.add", new Vector3( 40, 80, 600 ) );
		check.True( Link( rig, gate, end, "A", 0, 0 ), "wire an If" );
		gate.OutputKinds = "";
		Settle( wires );
		var line = wires.StrandsOf( end.GameObject ).FirstOrDefault();
		check.True( line is not null && line.Tone == CircuitWireColour.Unknown, "an If with no value yet has the accent" );
		if ( line is null ) return;
		foreach ( var kind in new[] { CircuitType.String, CircuitType.Entity } )
		{
			gate.OutputKinds = "Out=" + ((int)kind).ToString();
			wires.DrawThin();
			var tone = CircuitWireColour.Tone( 0, kind );
			check.True( line.Tone == tone && line.Lot.Lines[tone].Any( x => x.Start == line.Points[0] ), $"its line shows {kind} in the next frame" );
		}
		check.True( wires.StrandsOf( end.GameObject ).Contains( line ), "without building it again" );

		check.True( CircuitCableView.SetRoute( end, "A", CircuitCableView.Snapshot( end ), new CircuitRoute { Visible = true, Width = 0.4f } ), "make it a cable" );
		wires.DrawCables();
		var cable = wires.StrandsOf( end.GameObject ).FirstOrDefault( x => x.Batch is not null );
		check.True( cable is not null, "the cable is drawn" );
		if ( cable is null ) return;
		gate.OutputKinds = "Out=" + ((int)CircuitType.Bool).ToString();
		wires.DrawCables();
		check.Equal( CircuitWireColour.Tone( 0, CircuitType.Bool ), cable.Tone, "a cable follows as fast" );
		end.GameObject.DestroyImmediate();
		gate.GameObject.DestroyImmediate();
		wires.DrawCables();
		Settle( wires );
	}

	// Parts are looked at a few per frame, so give every one its turn.
	static void Settle( CircuitWireScene wires )
	{
		for ( var i = CircuitWireRegistry.State().Ids.Count / 128 + 2; i > 0; i-- ) wires.DrawThin();
	}

	static void Recolour( CircuitWireScene wires )
	{
		for ( var i = CircuitWireRegistry.State().Ids.Count / 8 + 2; i > 0; i-- ) wires.DrawThin();
	}

	static bool Ends( CircuitWireStrand strand, CircuitComponent source, CircuitComponent target ) =>
		strand.Points[0] == CircuitWireEndpoint.Center( source.GameObject ) &&
		strand.Points[strand.Points.Count - 1] == CircuitWireEndpoint.Center( target.GameObject );

	static bool Visible( CircuitComponent target, bool value ) =>
		CircuitCableView.SetVisibility( target, "A", CircuitCableView.Snapshot( target ), value );

	static bool Link( CircuitTestRig rig, CircuitComponent source, CircuitComponent target, string input, int group, int paint )
	{
		var result = CircuitWiring.Link( new CircuitLinkRequest
		{
			Caller = Connection.Local, Source = source, Output = "Out", Target = target,
			Input = input, Group = group, WirePaint = paint
		} );
		if ( result.Object.IsValid() ) rig.Keep( result.Object );
		return result.Ok;
	}
}
