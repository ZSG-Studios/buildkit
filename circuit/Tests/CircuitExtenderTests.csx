/// <summary>
/// The Sandbox Extender hooks as they behave without the Extender: nothing is loaded, and a library added to the
/// chip table is callable, is replaced by name and cannot break the table.
/// </summary>
public sealed class CircuitExtenderTestLibrary : CircuitChipExtension
{
	public double Value { get; set; }
	public bool Broken { get; set; }

	public override void Register( CircuitChipFunctions t )
	{
		if ( Broken ) throw new Exception( "broken on purpose" );
		var value = Value;
		t.Fn( "testExtra", "", "n", ( r, a ) => value );
	}
}

public static class CircuitExtenderTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			if ( Game.TypeLibrary.GetType( "Buildkit.Extender.Addons" ) is null )
			{
				CircuitExtenderLoader.Load();
				check.True( Game.TypeLibrary.GetType( "CircuitExtenderShared" ) is null, "no shared part without the Extender" );
				check.True( Game.TypeLibrary.GetType( "CircuitExtenderHost" ) is null, "no host part without the Extender" );
			}

			var chip = rig.Chip( "@persist A\nA = 1" );
			check.True( !chip.CodeFromGuest, "a new chip holds no guest code" );
			chip.CodeFromGuest = true;
			var upload = CircuitChipUploads.Upload( new CircuitChipRequest { Caller = Connection.Local, Target = chip, Bundle = new CircuitChipBundle { Source = "@persist B\nB = 2" }.Pack() } );
			check.True( upload.Ok, "the host can upload: " + upload.Reason );
			check.True( !chip.CodeFromGuest, "a program the host uploads is not guest code" );

			// As when a chip is pasted before the Extender part is there: it fails, then runs once the library arrives.
			var early = rig.Chip( "@persist R\nR = testExtra()" );
			check.True( !early.Running && !string.IsNullOrEmpty( early.Error ), "a chip fails without the function it uses" );
			CircuitChipLibrary.Extend( "test", new CircuitExtenderTestLibrary { Value = 7 } );
			check.True( !early.Running, "adding a library compiles nothing in the same call" );
			rig.Circuit.Run( 3, 0.05f );
			check.True( early.Running, "a failed chip runs once the library is there: " + early.Error );
			check.Equal( 7.0, CircuitChipTestRig.Number( early, "R" ), "and it uses the new function" );

			CircuitChipLibrary.Extend( "test", new CircuitExtenderTestLibrary { Value = 1 } );
			check.Equal( 1.0, rig.Num( "testExtra()" ), "an added function is callable" );
			CircuitChipLibrary.Extend( "test", new CircuitExtenderTestLibrary { Value = 2 } );
			check.Equal( 2.0, rig.Num( "testExtra()" ), "the same library name replaces it" );
			CircuitChipLibrary.Extend( "test", new CircuitExtenderTestLibrary { Broken = true } );
			check.Equal( 3.0, rig.Num( "1 + 2" ), "a broken library leaves the others working" );
		}
		finally
		{
			CircuitChipLibrary.Extend( "test", new CircuitChipExtension() );
			rig.Dispose();
		}

		return check.Result();
	}
}
