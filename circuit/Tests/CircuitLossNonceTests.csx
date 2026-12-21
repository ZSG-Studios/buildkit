/// <summary>The same first-click nonce cannot refresh a host preview or its deadline.</summary>
public static class CircuitLossNonceTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var first = Guid.NewGuid();
		var fresh = Guid.NewGuid();
		check.True( !CircuitPlacer.DuplicateFirst( Guid.Empty, first, false ), "initial request proceeds" );
		check.True( CircuitPlacer.DuplicateFirst( first, first, false ), "duplicate cannot overwrite pending signature" );
		check.True( !CircuitPlacer.DuplicateFirst( first, fresh, false ), "fresh preview may replace pending" );
		check.True( !CircuitPlacer.DuplicateFirst( first, first, true ), "second click reaches confirmation checks" );
		check.True( !CircuitPlacer.DuplicateFirst( Guid.Empty, Guid.Empty, false ) &&
			!CircuitPlacer.DuplicateFirst( first, Guid.Empty, false ), "nonce-free settings still apply" );

		const double started = 20;
		check.True( CircuitPlacer.CurrentNonce( first, started, first, 25.99 ), "original request remains usable" );
		check.True( !CircuitPlacer.CurrentNonce( first, started, first, 26 ) &&
			!CircuitPlacer.CurrentNonce( first, started, first, 31 ), "no six-second extension" );
		check.True( !CircuitPlacer.CurrentNonce( first, started, first, 19 ) &&
			!CircuitPlacer.CurrentNonce( first, started, fresh, 21 ) &&
			!CircuitPlacer.CurrentNonce( Guid.Empty, started, first, 21 ) &&
			!CircuitPlacer.CurrentNonce( Guid.Empty, started, Guid.Empty, 21 ), "rollback, mismatch, consumed and empty cannot confirm" );
		return check.Result();
	}
}
