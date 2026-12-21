//
// Generated from shared/addon-tests/FixedPressureTests.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
//

public static class CircuitFixedPressureTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		check.True( !CircuitFixedPressure.Pressured( 20, 15.99, 15.99, 29.99 ), "room before reserve" );
		check.True( CircuitFixedPressure.Pressured( 20, 16, 0, 0 ), "current step reserved" );
		check.True( CircuitFixedPressure.Pressured( 20, 0, 16, 0 ), "previous heavy step" );
		check.True( CircuitFixedPressure.Pressured( 20, 0, 0, 30 ), "late start" );
		check.True( CircuitFixedPressure.Pressured( 10, 8, 0, 0 ), "dynamic short step" );
		check.True( !CircuitFixedPressure.Pressured( 25, 16, 0, 25 ), "healthy step resumes" );
		var sample = new CircuitFixedPressure();
		check.True( sample.Busy(), "missing start cannot admit work" );
		sample.Attach( Game.ActiveScene );
		sample.Detach();
		check.True( sample.Busy(), "disabled runner has no stale headroom" );
		return check.Result();
	}
}