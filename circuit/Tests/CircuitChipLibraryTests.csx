/// <summary>
/// Every registered library function: it compiles when called with plain arguments of its
/// declared types and runs on a live chip without an internal error. The libraries register
/// what the docs list, every function names its library, and none clashes with a keyword.
/// </summary>
public static class CircuitChipLibraryTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var all = CircuitChipLibrary.Table().All;
		try
		{
			check.True( all.Count >= 280, $"the libraries register their functions ({all.Count})" );
			foreach ( var library in new[] { "core", "number", "string", "vector", "angle", "array", "table", "timer", "entity", "chat", "hologram", "find", "sound" } )
				check.True( all.Any( x => x.Library == library ), $"library {library} registers functions" );

			check.True( all.All( x => !string.IsNullOrEmpty( x.Library ) ), "every function names its library" );
			check.True( all.All( x => !CircuitChipLexer.IsKeyword( x.Name ) ), "no function is named like a keyword" );

			var signatures = all.Select( x => x.Signature ).ToList();
			check.Equal( signatures.Count, signatures.Distinct().Count(), "no signature is registered twice" );

			foreach ( var function in all )
			{
				var source = "@persist Hits\n" + Call( function );
				var errors = CircuitChipTestRig.Errors( source );
				check.Equal( "", errors, $"{function.Signature} compiles" );
				if ( errors.Length > 0 ) continue;

				var chip = rig.Chip( source );
				var error = CircuitChipTestRig.Error( chip );
				if ( function.Name == "error" ) check.True( error.Contains( "x" ), $"{function.Signature} halts with its message: {error}" );
				else check.Equal( "", error, $"{function.Signature} runs" );
				chip.GameObject.Destroy();
			}
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	/// <summary>
	/// A statement calling <paramref name="function"/> with a plain value of each parameter type.
	/// </summary>
	static string Call( CircuitChipFunction function )
	{
		var args = string.Join( ", ", function.Params.Select( x => Sample( x ) ) );
		var call = function.Receiver == CircuitChipType.Void
			? $"{function.Name}({args})"
			: $"({Sample( function.Receiver )}):{function.Name}({args})";

		return function.Returns == CircuitChipType.Void ? call : "local Result = " + call;
	}

	static string Sample( CircuitChipType type )
	{
		if ( type == CircuitChipType.Number ) return "1";
		if ( type == CircuitChipType.String ) return "\"x\"";
		if ( type == CircuitChipType.Vector ) return "vec(1, 2, 3)";
		if ( type == CircuitChipType.Angle ) return "ang(1, 2, 3)";
		if ( type == CircuitChipType.Entity ) return "entity()";
		if ( type == CircuitChipType.Array ) return "array(1, 2)";
		if ( type == CircuitChipType.Table ) return "table()";
		return "1";
	}
}
