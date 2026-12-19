//
// Host only. Chip library: execution control.
//

/// <summary>
/// Core functions: why this run happened (first, duped, inputClk), stopping (exit, error,
/// reset), quota readouts (ops, opsLeft, cpuUsage, perf) and toString for any value.
/// changed(Value) is built into the compiler (each call remembers its own last value).
/// </summary>
public static class CircuitChipCoreLib
{
	/// <summary>
	/// Adds the core functions to <paramref name="t"/>.
	/// </summary>
	public static void Register( CircuitChipFunctions t )
	{
		t.Fn( "first", "", "n", ( r, a ) => CircuitChipValues.Bool( r.First ) );
		t.Fn( "duped", "", "n", ( r, a ) => CircuitChipValues.Bool( r.Duped ) );
		t.Fn( "inputClk", "", "n", ( r, a ) => CircuitChipValues.Bool( r.InputClk ) );
		t.Fn( "exit", "", "", ( r, a ) => throw new CircuitChipStop() );
		t.Fn( "error", "s", "", ( r, a ) =>
		{
			r.Fail( "Error: " + Cut( (string)a[0], 200 ) );
			return null;
		} );
		t.Fn( "reset", "", "", ( r, a ) =>
		{
			CircuitChipSystem.RequestReset( r.Chip );
			throw new CircuitChipStop();
		} );

		t.Fn( "ops", "", "n", ( r, a ) => (double)r.Quota.TickOps );
		t.Fn( "opsLeft", "", "n", ( r, a ) => (double)Math.Max( 0, r.Policy.OpsPerTick - r.Quota.TickOps ) );
		t.Fn( "maxOps", "", "n", ( r, a ) => (double)r.Policy.OpsPerTick );
		t.Fn( "softOps", "", "n", ( r, a ) => (double)r.Policy.SoftOpsPerTick );
		t.Fn( "cpuUsage", "", "n", ( r, a ) => r.Quota.TickMs * 1000 );
		t.Fn( "perf", "", "n", ( r, a ) => CircuitChipValues.Bool( r.Quota.TickOps < r.Policy.SoftOpsPerTick && r.Quota.OpsDebt < r.Policy.OpsBurst / 2.0 ) );

		t.Fn( "toString", "n", "s", ( r, a ) => CircuitChipValues.Text( a[0] ) );
		t.Fn( "toString", "s", "s", ( r, a ) => a[0] );
		t.Fn( "toString", "v", "s", ( r, a ) => CircuitChipValues.Text( a[0] ) );
		t.Fn( "toString", "a", "s", ( r, a ) => CircuitChipValues.Text( a[0] ) );
		t.Fn( "toString", "e", "s", ( r, a ) => CircuitChipValues.Text( a[0] ) );
		t.Method( "n", "toString", "", "s", ( r, a ) => CircuitChipValues.Text( a[0] ) );
		t.Method( "v", "toString", "", "s", ( r, a ) => CircuitChipValues.Text( a[0] ) );
		t.Method( "a", "toString", "", "s", ( r, a ) => CircuitChipValues.Text( a[0] ) );
		t.Method( "e", "toString", "", "s", ( r, a ) => CircuitChipValues.Text( a[0] ) );
	}

	/// <summary>
	/// <paramref name="text"/> cut to <paramref name="length"/> characters.
	/// </summary>
	public static string Cut( string text, int length )
	{
		text ??= "";
		return text.Length > length ? text.Substring( 0, length ) : text;
	}
}
