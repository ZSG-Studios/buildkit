/// <summary>
/// Every holoCreate overload should produce the same cube when its supplied arguments
/// match the defaults. Exercise the chip compiler and the first run with the normal policy, on a
/// driven clock: the time limits have their own tests (CircuitChipQuotaTests, CircuitChipStartupQuotaTests).
/// </summary>
public static class CircuitChipCreateDefaultsTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var functions = new CircuitChipFunctions();
		CircuitChipHologramLib.Register( functions );
		var overloads = functions.All.Where( f => f.Name == "holoCreate" ).ToList();
		check.Equal( 6, overloads.Count, "six holoCreate overloads" );
		foreach ( var function in overloads )
			check.Equal( 10, function.Cost, "each create costs ten ops" );

		var rig = new CircuitChipTestRig();
		try
		{
			rig.Circuit.DriveClock( 0.001 );
			var origin = new Vector3( -2000, -2500, 2400 );
			var source = "@persist BadIndex BadPath\n"
				+ "holoCreate(1)\n"
				+ "holoCreate(2, entity():pos())\n"
				+ "holoCreate(3, entity():pos(), vec(1,1,1))\n"
				+ "holoCreate(4, entity():pos(), vec(1,1,1), ang())\n"
				+ "holoCreate(5, entity():pos(), vec(1,1,1), ang(), vec(255,255,255))\n"
				+ "holoCreate(6, entity():pos(), vec(1,1,1), ang(), vec(255,255,255), \"cube\")\n"
				+ "BadIndex = holoCreate(1000001):isValid()\n"
				+ "BadPath = holoCreate(7, entity():pos(), vec(1), ang(), vec(255), \"../bad.vmdl\"):isValid()";
			var chip = rig.Chip( source, origin );
			check.True( chip.Running, "first run succeeds: " + CircuitChipTestRig.Error( chip ) );
			if ( !chip.Running ) return check.Result();

			var holograms = CircuitChipTestRig.Runtime( chip ).Holograms;
			check.Equal( 6, holograms.Count, "only the six valid creates spawned" );
			check.Equal( 0.0, CircuitChipTestRig.Number( chip, "BadIndex" ), "out-of-range index refused" );
			check.Equal( 0.0, CircuitChipTestRig.Number( chip, "BadPath" ), "invalid model path refused" );
			for ( var index = 1; index <= 6; index++ )
			{
				var go = holograms.Get( index );
				check.True( go.IsValid(), $"overload {index} created its hologram" );
				if ( !go.IsValid() ) continue;
				check.Near( origin, go.WorldPosition, 0.01f, $"position {index}" );
				check.Near( Vector3.One, go.WorldScale, 0.001f, $"scale {index}" );
				check.Near( Rotation.Identity.Forward, go.WorldRotation.Forward, 0.001f, $"forward {index}" );
				check.Near( Rotation.Identity.Up, go.WorldRotation.Up, 0.001f, $"up {index}" );
				var renderer = go.GetComponent<ModelRenderer>();
				var look = go.GetComponent<CircuitChipHologram>();
				check.True( renderer.Model == Model.Cube && renderer.Tint == Color.White, $"white cube {index}" );
				check.True( look.ModelName == "cube" && look.Tint == Color.White, $"published look {index}" );
			}

			check.True( CircuitChipTestRig.Errors( "holoCreate()" ).Length > 0, "an index is required" );
			check.True( CircuitChipTestRig.Errors( "holoCreate(1, \"cube\")" ).Length > 0, "the second argument must be a position" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
