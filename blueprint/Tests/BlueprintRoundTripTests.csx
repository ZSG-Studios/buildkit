/// <summary>
/// A contraption of two props, welded and wired together (a ManualLink pair), one carrying a component
/// with [Property] data that points at the other, is copied and pasted elsewhere. Every transform, the
/// link pair, the weld and every property value comes back, pointing at the new objects.
/// </summary>
public static class BlueprintRoundTripTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 0 );
		try
		{
			var a = world.Prop( Vector3.Zero, "blueprint_rt_a" );
			var b = world.Prop( new Vector3( 80f, 0f, 0f ), "blueprint_rt_b" );
			b.WorldRotation = Rotation.FromYaw( 30f );
			b.WorldScale = new Vector3( 1f, 2f, 0.5f );

			var gadget = a.AddComponent<BlueprintTestGadget>();
			gadget.Power = 42.5f;
			gadget.Label = "hello blueprint";
			gadget.Tint = Color.Red;
			gadget.Armed = true;
			gadget.Target = b;

			world.Link( a, b );
			world.Weld( a, b );

			check.Equal( null, world.Copy( a ), "the copy is allowed" );
			check.Equal( 2, world.LastCount, "the copy takes both connected props" );
			var data = BlueprintData.Read( world.LastText );
			check.True( data is not null, "the copy comes back as blueprint JSON" );
			if ( data is null ) return check.Result();

			var offset = new Vector3( 0f, 0f, 300f );
			check.Equal( null, world.Paste( offset ), "the paste is allowed" );
			check.Equal( 2, world.LastTotal, "the paste will create two roots" );

			var job = BlueprintCallers.For( world.Caller ).Job;
			check.True( job is not null, "the paste is queued" );
			if ( job is null ) return check.Result();
			job.RunToEnd();
			check.True( job.IsDone && !job.IsCancelled, "the paste finishes" );

			var newA = job.Roots.FirstOrDefault( x => x.Name == "blueprint_rt_a" );
			var newB = job.Roots.FirstOrDefault( x => x.Name == "blueprint_rt_b" );
			check.True( newA.IsValid() && newB.IsValid(), "both props are pasted" );
			if ( !newA.IsValid() || !newB.IsValid() ) return check.Result();

			check.True( newA != a && newB != b, "the pasted props are new objects" );
			check.True( newA.Id != a.Id && newB.Id != b.Id, "the pasted props have new ids" );

			// The copy origin is a's position, so the paste puts a at the aim point lifted by the bounds.
			var expectedA = world.Base + offset + Vector3.Up * -data.Bounds.Mins.z;
			check.Near( expectedA, newA.WorldPosition, 0.1f, "a lands at the placement" );
			check.Near( b.WorldPosition - a.WorldPosition, newB.WorldPosition - newA.WorldPosition, 0.1f, "b keeps its offset from a" );
			check.Near( 30f, newB.WorldRotation.Angles().yaw, 0.1f, "b keeps its rotation" );
			check.Near( new Vector3( 1f, 2f, 0.5f ), newB.WorldScale, 0.001f, "b keeps its scale" );

			var newGadget = newA.GetComponent<BlueprintTestGadget>( true );
			check.True( newGadget.IsValid(), "the gadget component survives" );
			if ( newGadget.IsValid() )
			{
				check.Near( 42.5f, newGadget.Power, 0.0001f, "a float property survives" );
				check.Equal( "hello blueprint", newGadget.Label, "a string property survives" );
				check.Equal( Color.Red, newGadget.Tint, "a colour property survives" );
				check.True( newGadget.Armed, "a bool property survives" );
				check.True( newGadget.Target == newB, "an object reference points at the pasted b" );
			}

			var linkA = newA.GetComponentsInChildren<ManualLink>( true, true ).FirstOrDefault();
			var linkB = newB.GetComponentsInChildren<ManualLink>( true, true ).FirstOrDefault();
			check.True( linkA.IsValid() && linkB.IsValid(), "the link pair survives" );
			if ( linkA.IsValid() && linkB.IsValid() )
			{
				check.True( linkA.Body == linkB.GameObject, "a's link points at b's new link" );
				check.True( linkB.Body == linkA.GameObject, "b's link points at a's new link" );
			}

			var joint = newA.GetComponentsInChildren<FixedJoint>( true, true ).FirstOrDefault();
			check.True( joint.IsValid(), "the weld survives" );
			if ( joint.IsValid() )
			{
				check.True( joint.Body.IsValid() && joint.Body.Root == newB, "the weld joins the pasted b" );
				check.True( joint.GameObject.Enabled, "the weld is switched on after the paste" );
			}

			check.True( gadget.Target == b, "the original's reference is untouched" );
			check.True( a.IsValid() && b.IsValid(), "the originals are still there" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
