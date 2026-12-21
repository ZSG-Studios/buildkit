/// <summary>Two pastes of one upload must each own the entire reference graph.</summary>
public static class BlueprintRewriteTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 6 );
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 80f, 0f, 0f ) );
			var outside = world.Prop( new Vector3( 0f, 200f, 0f ) );
			world.Link( a, b );
			var left = a.AddComponent<BlueprintTestGadget>();
			var right = b.AddComponent<BlueprintTestGadget>();
			left.Label = "left";
			right.Label = "right";
			left.Target = b;
			left.Source = right;
			right.Target = outside;
			right.Source = outside.GetComponent<Rigidbody>();
			left.Wires.Add( new BlueprintTestWire { Input = "forward", Link = b, Source = right } );
			right.Wires.Add( new BlueprintTestWire { Input = "reverse", Link = a, Source = left } );

			var origin = new Transform( a.WorldPosition );
			var text = BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { a, b }, origin ), origin );
			check.True( text.Contains( outside.Id.ToString() ) && text.Contains( right.Source.Id.ToString() ), "both external references serialized" );
			check.Equal( null, world.Upload( text, BlueprintPolicy.Current().ChunkChars ), "upload shared clip" );
			var clip = BlueprintCallers.For( world.Caller ).Clip;
			check.True( clip is not null, "upload installed a clip" );
			if ( clip is null ) return check.Result();
			var original = clip.Data.Objects.ToJsonString();
			var used = new HashSet<Guid>();
			foreach ( var roots in new[] { new List<GameObject> { a, b }, world.PasteNow( new Vector3( 0, 0, 300 ) ), world.PasteNow( new Vector3( 0, 0, 600 ) ) } )
			{
				check.Equal( 2, roots.Count, "both linked roots present" );
				if ( roots.Count != 2 ) continue;
				foreach ( var root in roots )
				{
					foreach ( var obj in root.GetAllObjects( false ) )
					{
						check.True( obj.Id != Guid.Empty && used.Add( obj.Id ), "unique object id across all three assemblies" );
						foreach ( var component in obj.Components.GetAll() )
							check.True( component.Id != Guid.Empty && used.Add( component.Id ), "unique component id across all three assemblies" );
					}
				}

				var x = roots.Single( r => r.GetComponent<BlueprintTestGadget>().Label == "left" );
				var y = roots.Single( r => r.GetComponent<BlueprintTestGadget>().Label == "right" );
				var first = x.GetComponent<BlueprintTestGadget>();
				var second = y.GetComponent<BlueprintTestGadget>();
				check.True( first.Target == y && first.Source == second, "direct references stay local" );
				check.True( x == a ? second.Target == outside && second.Source == outside.GetComponent<Rigidbody>() :
					!second.Target.IsValid() && !second.Source.IsValid(), "external references cleared only on pastes" );
				var forward = first.Wires.Single();
				var reverse = second.Wires.Single();
				check.True( forward.Link == y && forward.Source == second && reverse.Link == x && reverse.Source == first, "both nested wires stay local" );
				var lx = x.GetComponentsInChildren<ManualLink>( true, true ).Single();
				var ly = y.GetComponentsInChildren<ManualLink>( true, true ).Single();
				check.True( lx.Body == ly.GameObject && ly.Body == lx.GameObject, "both ManualLink endpoints stay local" );
			}
			check.Equal( original, clip.Data.Objects.ToJsonString(), "held JSON unchanged after two pastes" );
		}
		finally
		{
			world.Clean();
		}
		return check.Result();
	}
}
