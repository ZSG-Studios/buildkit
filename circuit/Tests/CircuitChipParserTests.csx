/// <summary>
/// Chip parser: directives, every statement form, precedence, and error messages with line and
/// column.
/// </summary>
public static class CircuitChipParserTests
{
	public static string Run()
	{
		var check = new CircuitCheck();

		var program = Parse( "@name Test\n@inputs A B:vector [C D]:string\n@outputs Out\n@persist P:table\n@trigger A\nOut = A" );
		check.True( program is not null, "a full header parses" );
		if ( program is not null )
		{
			check.Equal( "Test", program.Name, "name" );
			check.Equal( "A:number B:vector C:string D:string", string.Join( " ", program.Inputs.Select( x => x.Name + ":" + CircuitChipTypes.Name( x.Type ) ) ), "typed input list" );
			check.Equal( "Out", program.Outputs[0].Name, "outputs default to number" );
			check.Equal( CircuitChipType.Table, program.Persist[0].Type, "persist type" );
			check.True( program.IsTrigger( "A" ) && !program.IsTrigger( "B" ), "trigger list" );
		}

		var all = Parse( "@inputs A\n@trigger none" );
		check.True( all is not null && !all.IsTrigger( "A" ), "@trigger none" );

		var statements = Parse(
			"if (1) { } elseif (2) { } else { }\n" +
			"while (0) { break }\n" +
			"do { continue } while (0)\n" +
			"for (I = 1, 10, 2) { }\n" +
			"foreach (K, V:number = array()) { }\n" +
			"switch (1) { case 1, X = 1 break default, X = 2 }\n" +
			"function number f(X, [Y Z]:vector, S:string) { return X }\n" +
			"event tick() { }\n" +
			"local L = 1, L++, L--, L += 2\n" +
			"X = Y = 3\n" +
			"R = array(), R[1, number] = 4" );
		check.True( statements is not null, "every statement form parses" );
		if ( statements is not null )
		{
			var kinds = statements.Root.Children.Select( x => x.Kind ).ToList();
			check.True( kinds.Contains( CircuitChipNodeKind.If ) && kinds.Contains( CircuitChipNodeKind.While ) && kinds.Contains( CircuitChipNodeKind.DoWhile ), "if / while / do" );
			check.True( kinds.Contains( CircuitChipNodeKind.For ) && kinds.Contains( CircuitChipNodeKind.Foreach ) && kinds.Contains( CircuitChipNodeKind.Switch ), "for / foreach / switch" );
			check.True( kinds.Contains( CircuitChipNodeKind.Function ) && kinds.Contains( CircuitChipNodeKind.Event ) && kinds.Contains( CircuitChipNodeKind.Local ), "function / event / local" );
			check.True( kinds.Contains( CircuitChipNodeKind.Increment ) && kinds.Contains( CircuitChipNodeKind.IndexAssign ), "increment / index assign" );
			var function = statements.Root.Children.First( x => x.Kind == CircuitChipNodeKind.Function );
			check.Equal( 4, function.Params.Count, "grouped parameters" );
			check.Equal( "vector", function.Params[2].TypeName, "group type" );
		}

		var precedence = Parse( "X = 1 + 2 * 3 ^ 2" );
		var sum = precedence?.Root.Children[0].Child( 0 );
		check.Equal( "+", sum?.Op, "+ binds looser than *" );
		check.Equal( "*", sum?.Child( 1 ).Op, "* binds looser than ^" );
		var power = Parse( "X = -2 ^ 2" )?.Root.Children[0].Child( 0 );
		check.Equal( CircuitChipNodeKind.Unary, power?.Kind, "-2^2 is -(2^2)" );

		Error( check, "X = (1 + 2", 1, 11, "Expected ')'", "missing paren" );
		Error( check, "A = 1\nif (A) {\n  B = 2\n", 2, 8, "never closed", "unclosed block points at the brace" );
		Error( check, "X = 1\n@inputs A", 2, 1, "Directives must come before any code", "late directive" );
		Error( check, "if (1) { } else if (2) { }", 1, 17, "elseif", "else if" );
		Error( check, "@bogus 1", 1, 1, "Unknown directive", "unknown directive" );
		Error( check, "@inputs a", 1, 1, "capital letter", "lowercase port" );
		Error( check, "@inputs A:widget", 1, 1, "Unknown type", "unknown port type" );
		Error( check, "X = print", 1, 5, "'('", "function name without call" );
		Error( check, "if (1) { function f() { } }", 1, 10, "top level", "nested function" );
		Error( check, "switch (1) { X = 1 }", 1, 14, "case", "switch body without case" );
		Error( check, "X = 1 +", 1, 8, "Expected", "dangling operator" );

		var deep = "X = " + new string( '(', 300 ) + "1" + new string( ')', 300 );
		check.True( Parse( deep ) is null, "very deep nesting is refused, not a stack overflow" );
		var blocks = string.Concat( Enumerable.Repeat( "if (1) {\n", 40 ) ) + new string( '}', 40 );
		var diagnostics = new List<CircuitChipDiagnostic>();
		check.True( CircuitChipParser.Parse( blocks, "", diagnostics ) is null && diagnostics[0].Message.Contains( "deeply" ), "very deep blocks are refused" );

		return check.Result();
	}

	static CircuitChipProgram Parse( string source )
	{
		var diagnostics = new List<CircuitChipDiagnostic>();
		return CircuitChipParser.Parse( source, "", diagnostics );
	}

	static void Error( CircuitCheck check, string source, int line, int column, string contains, string what )
	{
		var diagnostics = new List<CircuitChipDiagnostic>();
		var program = CircuitChipParser.Parse( source, "", diagnostics );
		check.True( program is null && diagnostics.Count > 0, what + ": fails" );
		if ( diagnostics.Count == 0 ) return;

		var first = diagnostics[0];
		check.True( first.Message.Contains( contains, StringComparison.OrdinalIgnoreCase ), what + ": message '" + first.Message + "' mentions " + contains );
		check.Equal( line + ":" + column, first.Line + ":" + first.Column, what + ": position" );
	}
}
