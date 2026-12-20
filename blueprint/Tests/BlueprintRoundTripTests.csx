/// <summary>
/// A contraption of two props, welded and wired together (a ManualLink pair), one carrying a component
/// with [Property] data that points at the other (an object, a component, and a list of Circuit-style
/// wires holding component references) plus a long multi-line Chip-style source, is copied, sent through
/// a chunked upload and pasted elsewhere. Every transform, the link pair, the weld, the owner and every
/// property value comes back, pointing at the new objects.
/// </summary>
public static class BlueprintRoundTripTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 0 );
		try
		{
			var steamId = world.Caller.SteamId.ToString();
			var hierarchyPrefix = steamId.Length == 17 ? "[" + steamId + "] " : "";
			var a = world.Prop( Vector3.Zero, hierarchyPrefix + hierarchyPrefix + "blueprint_rt_a" );
			var b = world.Prop( new Vector3( 80f, 0f, 0f ), "blueprint_rt_b" );
			b.WorldRotation = Rotation.FromYaw( 30f );
			b.WorldScale = new Vector3( 1f, 2f, 0.5f );

			var gadget = a.AddComponent<BlueprintTestGadget>();
			gadget.Power = 42.5f;
			gadget.Label = "hello blueprint";
			gadget.Tint = Color.Red;
			gadget.Armed = true;
			gadget.Target = b;

			var bGadget = b.AddComponent<BlueprintTestGadget>();
			bGadget.Label = "wire source";
			gadget.Source = b.GetComponent<Rigidbody>();

			var code = string.Join( "\n", Enumerable.Range( 0, 300 ).Select( i => "line " + i + ": x = x + " + i + "; // \"quoted\" {braces}\ttab" ) );
			gadget.Code = code;

			var links = world.Link( a, b );
			gadget.Wires = new List<BlueprintTestWire> { new BlueprintTestWire { Input = "in", Source = bGadget, Link = links[1] } };
			var weld = world.Weld( a, b );

			// The weld holder carries its own owner record, as Sandbox's constraint tools give it.
			Ownable.Set( weld.GameObject, null );

			check.Equal( null, world.Copy( a ), "the copy is allowed" );
			check.Equal( 2, world.LastCount, "the copy takes both connected props" );
			var data = BlueprintData.Read( world.LastText );
			check.True( data is not null, "the copy comes back as blueprint JSON" );
			if ( data is null ) return check.Result();

			// Send it back through a chunked upload, so the long source crosses chunk edges.
			BlueprintPolicy.Current().ChunkChars = 1000;
			check.True( world.LastText.Length > 3000, "the copy spans several chunks" );
			check.Equal( null, world.Upload( world.LastText, 1000 ), "the copy uploads in chunks" );
			check.True( world.LastDone && world.LastCount == 2, "the upload is ready with both props" );

			var offset = new Vector3( 0f, 0f, 300f );
			check.Equal( null, world.Paste( offset ), "the paste is allowed" );
			check.Equal( 2, world.LastTotal, "the paste will create two roots" );

			var job = BlueprintCallers.For( world.Caller ).Job;
			check.True( job is not null, "the paste is queued" );
			if ( job is null ) return check.Result();
			job.RunToEnd();
			check.True( job.IsDone && !job.IsCancelled, "the paste finishes" );

			var newA = job.Roots.FirstOrDefault( x => x.Name == hierarchyPrefix + "blueprint_rt_a" );
			var newB = job.Roots.FirstOrDefault( x => x.Name == hierarchyPrefix + "blueprint_rt_b" );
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

				var newBody = newB.GetComponent<Rigidbody>( true );
				check.True( newGadget.Source.IsValid() && newGadget.Source == newBody, "a component reference points at the pasted b's body" );
				check.Equal( code, newGadget.Code, "the long multi-line source survives unchanged" );

				var newBGadget = newB.GetComponent<BlueprintTestGadget>( true );
				check.Equal( 1, newGadget.Wires?.Count ?? 0, "the wire list survives" );
				var wire = newGadget.Wires?.FirstOrDefault();
				if ( wire is not null )
				{
					check.Equal( "in", wire.Input, "the wire's input id survives" );
					check.True( wire.Source.IsValid() && wire.Source == newBGadget, "the wire's component reference points at the pasted b's component" );
					check.True( wire.Link.IsValid() && wire.Link.Root == newB && wire.Link != links[1], "the wire's link points at the pasted b's link object" );
				}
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

			// Every pasted root and its constraint objects belong to the paster.
			foreach ( var root in new[] { newA, newB } )
			{
				var ownable = root.GetComponent<Ownable>( true );
				check.True( ownable.IsValid() && ownable.Owner == world.Caller, "a pasted root is owned by the paster: " + root.Name );
			}

			if ( joint.IsValid() )
			{
				var jointOwner = joint.GameObject.GetComponent<Ownable>( true );
				check.True( jointOwner.IsValid() && jointOwner.Owner == world.Caller, "the pasted weld's own owner record is the paster" );
			}

			check.True( gadget.Target == b, "the original's reference is untouched" );
			check.True( gadget.Wires[0].Source == bGadget, "the original wire is untouched" );
			check.True( a.IsValid() && b.IsValid(), "the originals are still there" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
