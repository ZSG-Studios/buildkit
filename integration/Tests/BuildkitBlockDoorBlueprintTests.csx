/// <summary>Compare a closed BuilderProp checkpoint with the same block copied while open and translucent.</summary>
public static class BuildkitBlockDoorBlueprintTests
{
	const string Panel = "bk_bh_block";
	const string Signal = "bk_bh_power";
	static Vector3 Size() => new Vector3( 8, 48, 96 );
	static Color Tint() => new Color( 0.28f, 0.72f, 0.53f, 0.75f );

	public static string Run()
	{
		var check = new BuildkitCheck();
		// Keep all three unfiltered passability rays above the map and outside the shared paste lane.
		var rig = new BuildkitRig( -5 );
		rig.Base += Vector3.Up * 3200f;
		try
		{
			var source = (CircuitConstant)rig.Circuit( "input.constant", Vector3.Zero, Signal );
			var go = new GameObject( false, Panel );
			rig.Track( new[] { go } );
			go.Tags.Add( "removable" );
			go.WorldTransform = new Transform( rig.Base + Vector3.Forward * 128f, Rotation.FromYaw( 31 ) );
			var block = go.AddComponent<BuilderProp>();
			block.Shape = BuilderCatalog.Shape.Box;
			block.Size = Size();
			block.Renderer = go.AddComponent<ModelRenderer>();
			block.Collider = go.AddComponent<ModelCollider>();
			block.Rebuild();
			go.AddComponent<Rigidbody>().MotionEnabled = false;
			Ownable.Set( go, rig.Caller );
			go.Enabled = true;
			if ( !CircuitDoorTarget.ReadyBlock( block, go ) ) return "source block geometry missing";
			block.Renderer.Tint = Tint();
			var pose = go.WorldTransform;
			var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
			{
				Caller = rig.Caller, Entry = "control.fading_door", WeldTo = go, Surface = pose
			} );
			if ( result.Object.IsValid() && result.Object != go ) rig.Track( new[] { result.Object } );
			var door = go.GetComponent<CircuitFadingDoor>();
			if ( !result.Ok || !result.Object.IsValid() || result.Object == go || !door.IsValid() )
				return "source block attachment failed " + result.Reason;
			door.Activation = CircuitDoorActivation.Hold;
			var reason = rig.Wire( source, "Out", door, "Open" );
			if ( reason != null ) return "source Open wire failed " + reason;
			Drive( source, false );
			RoundTrip( check, rig, source, door, false, "closed capture", 500f );
			Drive( source, true );
			RoundTrip( check, rig, source, door, true, "faded capture", 1000f );
			Drive( source, false );
			State( check, door, false, "original final close" );
			check.True( go.GetComponent<BuilderProp>() == block && door.Owner == rig.Caller &&
				(go.WorldPosition - pose.Position).Length < 0.01f && go.WorldRotation.Distance( pose.Rotation ) < 0.01f,
				"original block, ownership and pose retained" );
		}
		finally { rig.Clean(); }
		return check.Result();
	}

	static void Drive( CircuitConstant source, bool high )
	{
		source.Value = high ? 1 : 0;
		CircuitSystem.Step( 0 );
		CircuitSystem.Step( 0 );
	}

	static void RoundTrip( BuildkitCheck check, BuildkitRig rig, CircuitConstant source, CircuitFadingDoor door,
		bool high, string label, float height )
	{
		State( check, door, high, label + " before copy" );
		var wire = door.WireInto( "Open" );
		var session = BlueprintCallers.For( rig.Caller );
		var previous = session.Clip;
		var text = rig.Copy( source.GameObject );
		var fresh = text != null && rig.LastReason is null && rig.LastCount == 2 &&
			session.CopyJob is null && session.Clip != previous && session.Clip?.Data?.Text == text;
		check.True( fresh, label + " fresh copy pair " + rig.LastCount + " " + rig.LastReason );
		if ( !fresh ) return;
		State( check, door, high, label + " source after serialization" );
		var roots = rig.Paste( Vector3.Up * height );
		rig.Track( roots );
		var job = session.Job;
		check.True( job != null && job.IsDone && !job.IsCancelled && job.Refusal is null && job.Spawned == 2,
			label + " paste completion " + rig.LastReason + " " + job?.Refusal );
		var copy = BuildkitRig.CircuitOn( roots, Panel ) as CircuitFadingDoor;
		var sender = BuildkitRig.CircuitOn( roots, Signal ) as CircuitConstant;
		var distinct = roots.Count == 2 && copy.IsValid() && sender.IsValid() &&
			copy.GameObject != door.GameObject && sender.GameObject != source.GameObject;
		check.True( distinct, label + " independent pasted pair " + roots.Count + " " + rig.LastReason );
		if ( !distinct ) return;
		var block = copy.GameObject.GetComponent<BuilderProp>();
		if ( !block.IsValid() || !block.Renderer.IsValid() || !block.Collider.IsValid() ||
			block.Renderer.GameObject != copy.GameObject || block.Collider.GameObject != copy.GameObject )
		{
			check.True( false, label + " missing or foreign BuilderProp renderer/collider" );
			return;
		}
		Colour( check, block.Renderer.Tint, 0.75f, label + " before geometry rebuild" );
		// The synchronous rig has no client update between deserialization and the trace.
		block.Rebuild();
		CircuitSystem.Step( 0 );
		CircuitSystem.Step( 0 );
		check.True( copy.Owner == rig.Caller && sender.Owner == rig.Caller &&
			CircuitDoorTarget.OwnedBy( copy.GameObject, rig.Caller.Id ), label + " pasted ownership" );
		var remapped = copy.WireInto( "Open" );
		check.True( remapped != null && remapped.Source == sender && remapped.Output == "Out" && remapped != wire,
			label + " remapped Open wire" );
		check.True( sender.Value == (high ? 1 : 0) && copy.Input( "Open" ).IsOn == high, label + " restored level" );
		State( check, copy, false, label + " settled without replay" );
		State( check, door, high, label + " source after paste" );
		Drive( sender, false );
		State( check, copy, false, label + " rearmed low" );
		Drive( sender, true );
		State( check, copy, true, label + " fresh rising edge" );
		State( check, door, high, label + " source during copy opening" );
		Drive( sender, false );
		State( check, copy, false, label + " Hold release" );
		State( check, door, high, label + " source after copy closing" );
		check.True( door.WireInto( "Open" ) == wire && wire?.Source == source &&
			source.Value == (high ? 1 : 0) && copy.WireInto( "Open" ) == remapped,
			label + " original level and independent wire identities retained" );
	}

	static void Colour( BuildkitCheck check, Color actual, float alpha, string label )
	{
		var tint = Tint();
		check.True( MathF.Abs( actual.r - tint.r ) < 0.01f && MathF.Abs( actual.g - tint.g ) < 0.01f &&
			MathF.Abs( actual.b - tint.b ) < 0.01f, label + " RGB " + actual );
		check.Near( alpha, actual.a, 0.01f, label + " alpha" );
	}

	static void State( BuildkitCheck check, CircuitFadingDoor door, bool open, string label )
	{
		door.AdvanceFade( 0.2f );
		var go = door.GameObject;
		var block = go.GetComponent<BuilderProp>();
		check.True( door.Activation == CircuitDoorActivation.Hold, label + " Hold mode" );
		check.Equal( open, door.IsOpen, label + " open state" );
		check.Equal( open, door.Output( "IsOpen" ).IsOn, label + " IsOpen output" );
		check.Equal( open, door.FadeActive, label + " fade snapshot active" );
		if ( open ) Colour( check, door.OriginalTint, 0.75f, label + " original tint" );
		if ( !block.IsValid() || !block.Renderer.IsValid() || !block.Collider.IsValid() )
		{
			check.True( false, label + " missing block geometry" );
			return;
		}
		Colour( check, block.Renderer.Tint, open ? 0.4125f : 0.75f, label + " renderer" );
		check.True( block.Shape == BuilderCatalog.Shape.Box && (block.Size - Size()).Length < 0.01f, label + " box recipe" );
		var model = block.Renderer.Model;
		check.True( block.Renderer.Active && model is not null && !model.IsError &&
			block.Collider.Model == model && !block.Collider.IsTrigger, label + " renderer and collider model" );
		if ( model is null || model.IsError ) return;
		var centre = go.WorldTransform.PointToWorld( model.Bounds.Center );
		var span = go.WorldRotation.Forward * 24f;
		var trace = go.Scene.Trace.Ray( centre - span, centre + span ).Run();
		check.True( open ? !trace.Hit : trace.Hit && trace.GameObject == go,
			label + (open ? " open trace must miss" : " closed trace must hit this block") +
			$" at {centre}, hit={trace.Hit}, object={trace.GameObject?.Name}, origin={trace.GameObject?.WorldPosition}, scale={trace.GameObject?.WorldScale}, inside={trace.StartedSolid}, position={trace.HitPosition}, same={trace.GameObject == go}" );
	}
}
