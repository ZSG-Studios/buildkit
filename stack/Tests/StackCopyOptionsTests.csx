/// <summary>
/// Material, colour and physics surface are copied only when asked; skin and scale always are.
/// </summary>
public static class StackCopyOptionsTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var prop = StackFixture.Prop();
		prop.WorldScale = new Vector3( 1, 1, 2 );
		var all = new List<GameObject>();

		var tint = new Color( 0.2f, 0.4f, 0.6f, 1f );
		var material = Material.Load( "materials/default.vmat" );
		var surface = Surface.FindByName( "metal" ) ?? Surface.FindByName( "wood" ) ?? Surface.FindByName( "water" );

		try
		{
			prop.GetComponent<Prop>().Tint = tint;
			var renderer = prop.GetComponent<ModelRenderer>();
			check.True( renderer.IsValid(), "the source has a renderer" );
			if ( renderer.IsValid() ) renderer.MaterialOverride = material;
			check.True( surface is not null, "a surface to copy exists" );
			prop.GetComponent<Collider>().Surface = surface;

			var on = StackFixture.Request( 1 );
			on.CopyColour = true;
			on.CopyMaterial = true;
			on.CopyPhysics = true;
			var copied = StackFixture.Job( prop, on );
			StackFixture.Run( copied );
			all.AddRange( copied.Copies() );
			var copy = copied.Copies()[0];

			check.Equal( tint, copy.GetComponent<Prop>().Tint, "colour copied" );
			check.Equal( material, copy.GetComponent<ModelRenderer>()?.MaterialOverride, "material copied" );
			foreach ( var collider in copy.GetComponents<Collider>() )
				check.Equal( surface, collider.Surface, "surface copied" );
			check.Near( new Vector3( 1, 1, 2 ), copy.WorldScale, 0.001f, "scale copied" );
			check.Equal( prop.GetComponent<Prop>().MaterialGroup, copy.GetComponent<Prop>().MaterialGroup, "skin copied" );

			var off = StackFixture.Job( prop, StackFixture.Request( 1 ) );
			StackFixture.Run( off );
			all.AddRange( off.Copies() );
			var plain = off.Copies()[0];
			check.True( plain.GetComponent<Prop>().Tint != tint, "colour not copied" );
			check.True( plain.GetComponent<ModelRenderer>()?.MaterialOverride != material, "material not copied" );
			foreach ( var collider in plain.GetComponents<Collider>() )
				check.True( collider.Surface != surface, "surface not copied" );
		}
		finally
		{
			StackFixture.Destroy( all );
			StackFixture.Destroy( prop );
		}

		return check.Result();
	}
}
