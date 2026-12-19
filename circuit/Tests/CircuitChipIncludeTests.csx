/// <summary>
/// #include: bundles pack and unpack (and refuse damaged or oversized data), Gather follows
/// includes through a reader, included functions and statements run where they're included,
/// and missing files, cycles, directives in included files, too many includes and errors
/// inside included files are reported with the right file and line.
/// </summary>
public static class CircuitChipIncludeTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			var bundle = new CircuitChipBundle { Source = "#include \"lib/math\"\nR = twice(4)" };
			bundle.Includes["lib/math"] = "function number twice(X) { return X * 2 }";
			var unpacked = CircuitChipBundle.Unpack( bundle.Pack() );
			check.Equal( bundle.Source, unpacked?.Source, "pack/unpack keeps the source" );
			check.Equal( bundle.Includes["lib/math"], unpacked?.Includes.GetValueOrDefault( "lib/math" ), "and the includes" );
			check.Equal( "plain", CircuitChipBundle.Unpack( "plain" ).Source, "unpacked text is a bare source" );
			check.True( CircuitChipBundle.Unpack( "chip1 1\nlib\n999\nshort" ) is null, "a damaged bundle is refused" );
			check.True( CircuitChipBundle.Unpack( "chip1 99\n", 16 ) is null, "too many includes are refused" );
			check.True( CircuitChipBundle.Unpack( "chip1 x\n" ) is null, "a bad count is refused" );

			var files = new Dictionary<string, string>
			{
				["a"] = "#include \"b\"\nfunction number fa() { return fb() + 1 }",
				["b"] = "function number fb() { return 10 }",
				["c"] = "#include \"c\""
			};
			var gathered = CircuitChipBundle.Gather( "#include \"a\"\n#include \"missing\"", ( string path ) => files.GetValueOrDefault( path ) );
			check.True( gathered.Includes.ContainsKey( "a" ) && gathered.Includes.ContainsKey( "b" ), "Gather follows nested includes" );
			check.True( !gathered.Includes.ContainsKey( "missing" ), "and skips missing files" );
			check.Equal( 1, CircuitChipBundle.Gather( "#include \"c\"", ( string path ) => files.GetValueOrDefault( path ) ).Includes.Count, "a file including itself is read once" );
			check.Equal( 1, CircuitChipBundle.Gather( "#include \"a\"", ( string path ) => files.GetValueOrDefault( path ), 1 ).Includes.Count, "Gather stops at maxFiles" );

			check.Equal( 8.0, Run( rig, bundle ), "an included function runs" );
			var nested = new CircuitChipBundle { Source = "#include \"a\"\nR = fa()" };
			foreach ( var file in gathered.Includes ) nested.Includes[file.Key] = file.Value;
			check.Equal( 11.0, Run( rig, nested ), "nested includes" );

			var statements = new CircuitChipBundle { Source = "R = 1\n#include \"add\"\n#include \"add\"" };
			statements.Includes["add"] = "R += 5";
			check.Equal( 11.0, Run( rig, statements ), "an included file's statements run where it is included" );

			check.True( Errors( new CircuitChipBundle { Source = "#include \"gone\"" } ).Contains( "gone" ), "a missing include is reported" );
			var cycle = new CircuitChipBundle { Source = "#include \"x\"" };
			cycle.Includes["x"] = "#include \"y\"";
			cycle.Includes["y"] = "#include \"x\"";
			check.True( Errors( cycle ).Contains( "includes itself" ), "an include cycle is reported" );
			var directive = new CircuitChipBundle { Source = "#include \"d\"" };
			directive.Includes["d"] = "@inputs A";
			check.True( Errors( directive ).Contains( "directives" ), "directives in an included file are refused" );

			var many = new CircuitChipBundle { Source = "" };
			for ( var i = 0; i < 5; i++ )
			{
				many.Source += $"#include \"f{i}\"\n";
				many.Includes["f" + i] = "X" + i + " = 1";
			}
			check.True( CircuitChipCompiler.Compile( many, 3 ).Diagnostics.Any( x => x.Message.Contains( "at most 3" ) ), "too many includes are refused" );

			var broken = new CircuitChipBundle { Source = "X = 1\n#include \"bad\"" };
			broken.Includes["bad"] = "Y = 1\nZ = nope()";
			var diagnostics = CircuitChipCompiler.Compile( broken ).Diagnostics;
			check.True( diagnostics.Any( x => x.File == "bad" && x.Line == 2 ), "errors inside an include name its file and line: " + string.Join( "; ", diagnostics.Select( x => x.File + ":" + x.ToString() ) ) );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	static string Errors( CircuitChipBundle bundle ) => string.Join( "\n", CircuitChipCompiler.Compile( bundle ).Diagnostics.Select( x => x.ToString() ) );

	static double Run( CircuitChipTestRig rig, CircuitChipBundle bundle )
	{
		bundle.Source = "@persist R\n" + bundle.Source;
		var chip = rig.Chip( "" );
		CircuitChipSystem.Program( chip, bundle, CircuitChipCompiler.Compile( bundle ) );
		return CircuitChipTestRig.Number( chip, "R" );
	}
}
