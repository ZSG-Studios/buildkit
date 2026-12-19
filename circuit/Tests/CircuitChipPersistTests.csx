/// <summary>
/// Chip variables between runs: @persist globals and outputs keep their values, plain globals
/// go back to their default after every run (unless @strict), first() is true only on the first
/// run and duped() only for a chip loaded or pasted, and changed() remembers per call.
/// </summary>
public static class CircuitChipPersistTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			var chip = rig.Chip( "@inputs A\n@outputs Out\n@persist Kept\nKept++\nif (Kept == 1) { Plain = 1 }\nOut = Kept * 10 + Plain" );
			check.Equal( 11.0, CircuitTestRig.Number( chip, "Out" ), "first run" );
			rig.Circuit.Feed( chip, "A", 1.0 );
			check.Equal( 20.0, CircuitTestRig.Number( chip, "Out" ), "persist kept, plain reset" );

			var strict = rig.Chip( "@inputs A\n@outputs Out\n@strict\n@persist Runs\nRuns++\nif (Runs == 1) { Plain = 5 }\nOut = Plain" );
			rig.Circuit.Feed( strict, "A", 1.0 );
			check.Equal( 5.0, CircuitTestRig.Number( strict, "Out" ), "@strict keeps plain globals" );

			var outputs = rig.Chip( "@inputs A\n@outputs Out\nOut += 5" );
			rig.Circuit.Feed( outputs, "A", 1.0 );
			check.Equal( 10.0, CircuitTestRig.Number( outputs, "Out" ), "outputs keep their value" );

			var first = rig.Chip( "@inputs A\n@outputs First Duped\nFirst = first()\nDuped = duped()" );
			check.Equal( 1.0, CircuitTestRig.Number( first, "First" ), "first() on the first run" );
			check.Equal( 0.0, CircuitTestRig.Number( first, "Duped" ), "a placed chip isn't duped" );
			rig.Circuit.Feed( first, "A", 1.0 );
			check.Equal( 0.0, CircuitTestRig.Number( first, "First" ), "first() only once" );

			// A chip coming back (loaded or pasted) starts as a dupe.
			first.Enabled = false;
			first.Enabled = true;
			check.Equal( 1.0, CircuitTestRig.Number( first, "Duped" ), "duped() for a chip that comes back" );

			var changed = rig.Chip( "@inputs A B\n@outputs CA CB\nCA = changed(A)\nCB = changed(B)" );
			check.Equal( 1.0, CircuitTestRig.Number( changed, "CA" ), "changed() is true the first time" );
			rig.Circuit.Feed( changed, "A", 2.0 );
			check.Equal( 1.0, CircuitTestRig.Number( changed, "CA" ), "changed(A) when A changed" );
			check.Equal( 0.0, CircuitTestRig.Number( changed, "CB" ), "changed(B) is false" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
