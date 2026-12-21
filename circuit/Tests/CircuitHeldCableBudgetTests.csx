/// <summary>The held routed-line allowance is shared and admits complete routes only.</summary>
public static class CircuitHeldCableBudgetTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		CircuitCableView.ResetHeld();
		try
		{
			check.True( !CircuitCableView.AdmitHeld( -1 ) && !CircuitCableView.AdmitHeld( 0 ) &&
				!CircuitCableView.AdmitHeld( 18 ), "only full routes of one to 17 segments are eligible" );

			var admitted = 0;
			for ( var route = 0; route < 30; route++ )
			{
				if ( CircuitCableView.AdmitHeld( 17 ) ) admitted += 17;
			}
			check.Equal( 510, admitted, "the same frame admits thirty maximum-size routes" );
			check.True( !CircuitCableView.AdmitHeld( 3 ), "a route that does not fit is refused whole" );
			check.True( CircuitCableView.AdmitHeld( 2 ), "refusing a larger route does not spend its two-segment remainder" );
			check.True( !CircuitCableView.AdmitHeld( 1 ), "segment 513 is refused across all submitted routes" );

			CircuitCableView.ResetHeld();
			check.True( CircuitCableView.AdmitHeld( 17 ), "reset clears the prior allowance" );
		}
		finally { CircuitCableView.ResetHeld(); }
		return check.Result();
	}
}
