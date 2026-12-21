/// <summary>Pure checks for warning selection for the owner of the edit preview.</summary>
public static class CircuitEditWarningTests
{
	const string Wire = "input.button [00000000-0000-0000-0000-000000000001].Out → gate.and [00000000-0000-0000-0000-000000000002].A";
	const string Native = "* Button [00000000-0000-0000-0000-000000000003].Pressed → gate.and [00000000-0000-0000-0000-000000000002].B";
	const string Local = "Review {count} connections before proceeding.";
	const string Fallback = "Remove {count} connections?";

	public static string Run()
	{
		var check = new CircuitCheck();
		var rows = Wire + "\n" + Native;
		check.Equal( "Review 2 connections before proceeding.", CircuitEditWarning.Resolve( rows, Local, Fallback ),
			"usable local wording takes priority over a different host template" );
		check.Equal( "Review 2 connections before proceeding.", CircuitEditWarning.Resolve( rows, Local, null ),
			"usable local warning needs no fallback" );
		check.Equal( "Remove 2 connections?", CircuitEditWarning.Resolve( rows, "circuit.refuse.confirm_change", Fallback ),
			"unresolved local warning uses host fallback" );
		check.Equal( "Remove 2 connections?", CircuitEditWarning.Resolve( rows, "#circuit.refuse.confirm_change", Fallback ),
			"hash-prefixed unresolved key uses host fallback" );
		check.Equal( "Remove 2 connections?", CircuitEditWarning.Resolve( rows, null, Fallback ),
			"absent local warning uses host fallback" );

		check.Equal( "Remove 0 connections?", CircuitEditWarning.Resolve( "", null, Fallback ),
			"empty wire receipt keeps an explicit zero" );
		check.Equal( "Release the pairing and remove 0 wires.", CircuitEditWarning.Resolve( "!1:", null,
			"Release the pairing and remove {count} wires." ), "pair-only zero is valid" );
		check.Equal( "Release the pairing weld and remove 0 wires.", CircuitEditWarning.Resolve( "!2:", null,
			"Release the pairing weld and remove {count} wires." ), "weld-only zero is valid" );
		check.Equal( "Release the pairing weld and remove 2 wires.", CircuitEditWarning.Resolve( "!2:" + rows, null,
			"Release the pairing weld and remove {count} wires." ), "only wire rows contribute to the count" );
		var atLimit = string.Join( "\n", Enumerable.Repeat( Wire, 128 ) );
		check.Equal( "Remove 128 connections?", CircuitEditWarning.Resolve( atLimit, null, Fallback ),
			"full receipt substitutes the exact count" );

		foreach ( var bad in new[] { "No count", "{count} and {count}", "{count} {other}", "{count} }",
			"#Result {count}", "Result {count} #hash", "<b>{count}</b>", "Remove {count}\nnow",
			"Remove\t{count}", "Remove {count}\u007f", new string( 'x', 234 ) + "{count}" } )
		{
			check.Equal( "Remove 2 connections?", CircuitEditWarning.Resolve( rows, bad, Fallback ),
				"invalid local template uses valid fallback: " + bad );
			check.Equal( null, CircuitEditWarning.Resolve( rows, null, bad ), "invalid fallback is refused: " + bad );
		}
		var maxTemplate = new string( 'x', 233 ) + "{count}";
		check.Equal( new string( 'x', 233 ) + "2", CircuitEditWarning.Resolve( rows, maxTemplate, Fallback ),
			"240-character template is accepted" );
		check.Equal( null, CircuitEditWarning.Resolve( rows, null, null ), "absent local and host warnings are refused" );
		check.Equal( null, CircuitEditWarning.Resolve( rows, "", "" ), "empty local and host warnings are refused" );

		foreach ( var bad in new[] { null, "!0:", "!3:", "!1", "!2;" + Wire, Wire + "\r\n" + Native,
			Wire + "\n\n" + Native, rows + "\n", atLimit + "\n" + Wire, new string( 'x', 30001 ) } )
			check.Equal( null, CircuitEditWarning.Resolve( bad, Local, Fallback ),
				"valid templates cannot authorize a malformed receipt" );
		return check.Result();
	}
}
