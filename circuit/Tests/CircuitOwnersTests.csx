//
// Generated from shared/addon-tests/OwnersTests.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Test-only: lives in Circuit's Tests folder, which is never published.
//

/// <summary>
/// CircuitOwners: the local player counts as connected, an unknown id and Guid.Empty don't, a
/// simulated owner does until the seam is cleared, and an object keyed to a simulated owner reports
/// that owner (from any of its children) while the seam holds it.
/// </summary>
public static class CircuitOwnersTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var seam = CircuitOwners.State();
		check.True( CircuitOwners.IsEmpty(), "the seam starts empty" );
		var me = Connection.Local;
		var root = new GameObject( true, "circuit_owners_test" );
		var child = new GameObject( root, true, "circuit_owners_test_child" );
		try
		{
			check.True( me is not null && CircuitOwners.Connected( me.Id ), "the local player is connected" );
			check.True( !CircuitOwners.Connected( Guid.Empty ), "Guid.Empty never is" );
			var ghost = Guid.NewGuid();
			check.True( !CircuitOwners.Connected( ghost ), "an unknown id isn't" );

			var fallback = Guid.NewGuid();
			check.Equal( fallback, CircuitOwners.KeyOf( child, fallback ), "outside tests the fallback is the key" );

			seam.Simulated.Add( ghost );
			seam.Keys[root] = ghost;
			check.True( !CircuitOwners.IsEmpty(), "the seam holds the simulated owner" );
			check.True( CircuitOwners.Connected( ghost ), "a simulated owner counts as connected" );
			check.Equal( ghost, CircuitOwners.KeyOf( child, fallback ), "a child reports its root's key" );
			check.Equal( fallback, CircuitOwners.KeyOf( null, fallback ), "no object, the fallback" );

			var ids = new HashSet<Guid>();
			CircuitOwners.AddConnectedIds( ids );
			check.True( ids.Contains( ghost ), "the simulated owner is listed" );
			check.True( me is null || ids.Contains( me.Id ), "and so is the local player" );
		}
		finally
		{
			CircuitOwners.Clear();
			root.Destroy();
		}
		check.True( CircuitOwners.IsEmpty(), "the seam ends empty" );
		return check.Result();
	}
}
