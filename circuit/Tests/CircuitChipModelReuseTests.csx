/// <summary>
/// Rounded indices update the same object. Distinct indices using the same model
/// still need separate objects, current ownership and separate quota charges.
/// </summary>
public static class CircuitChipModelReuseTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			var origin = new Vector3( -2000, -2500, 2400 );
			var chip = rig.Chip( "@persist N", origin );
			var items = CircuitChipTestRig.Runtime( chip ).Holograms;
			var owner = items.OwnerId;
			var before = CircuitChipSystem.HologramsOf( owner );
			var first = items.Create( 1.25, origin, Vector3.One, new Angles( 0, 0, 0 ), Color.White, "" );
			var second = items.Create( 2, origin, Vector3.One, new Angles( 0, 0, 0 ), Color.White, "cube" );
			check.True( first.IsValid() && second.IsValid() && first != second, "two cube slots create distinct objects" );
			if ( !first.IsValid() || !second.IsValid() ) return check.Result();
			check.True( items.Get( 1 ) == first && items.Get( 2 ) == second, "create and get normalize indices alike" );
			check.True( CircuitChipSystem.OwnerOf( first ) == Connection.Local && CircuitChipSystem.OwnerOf( second ) == Connection.Local, "both cubes belong to the chip owner" );
			check.Equal( before + 2, CircuitChipSystem.HologramsOf( owner ), "each new slot charges once" );

			var again = items.Create( 0.75, origin, Vector3.One, new Angles( 0, 0, 0 ), Color.White, "sphere" );
			check.True( again == first && first.GetComponent<ModelRenderer>().Model == Model.Sphere, "a rounded alias updates its existing object" );
			check.True( second.GetComponent<ModelRenderer>().Model == Model.Cube, "the other cube is unchanged" );
			check.True( items.Create( double.NaN, origin, Vector3.One, new Angles( 0, 0, 0 ), Color.White, "cube" ) is null, "invalid index is refused" );
			check.Equal( 2, items.Count, "updates and invalid indices add no slots" );
			check.Equal( before + 2, CircuitChipSystem.HologramsOf( owner ), "updates and refusals do not charge quota" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
