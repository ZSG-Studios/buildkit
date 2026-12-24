//
// Generated from shared/addon-tests/OwnersTests.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Test-only: lives in Surface's Tests folder, which is never published.
//

/// <summary>
/// SurfaceOwners: the local player counts as connected, an unknown id and Guid.Empty don't, a
/// simulated owner does until the seam is cleared, and an object keyed to a simulated owner reports
/// that owner (from any of its children) while the seam holds it.
/// </summary>
public static class SurfaceOwnersTests
{
	public static string Run()
	{
		var check = new SurfaceCheck();
		var seam = SurfaceOwners.State();
		check.True( SurfaceOwners.IsEmpty(), "the seam starts empty" );
		var me = Connection.Local;
		var root = new GameObject( true, "surface_owners_test" );
		var child = new GameObject( root, true, "surface_owners_test_child" );
		try
		{
			check.True( me is not null && SurfaceOwners.Connected( me.Id ), "the local player is connected" );
			check.True( !SurfaceOwners.Connected( Guid.Empty ), "Guid.Empty never is" );
			var ghost = Guid.NewGuid();
			check.True( !SurfaceOwners.Connected( ghost ), "an unknown id isn't" );

			var fallback = Guid.NewGuid();
			check.Equal( fallback, SurfaceOwners.KeyOf( child, fallback ), "outside tests the fallback is the key" );

			seam.Simulated.Add( ghost );
			seam.Keys[root] = ghost;
			check.True( !SurfaceOwners.IsEmpty(), "the seam holds the simulated owner" );
			check.True( SurfaceOwners.Connected( ghost ), "a simulated owner counts as connected" );
			check.Equal( ghost, SurfaceOwners.KeyOf( child, fallback ), "a child reports its root's key" );
			check.Equal( fallback, SurfaceOwners.KeyOf( null, fallback ), "no object, the fallback" );

			var ids = new HashSet<Guid>();
			SurfaceOwners.AddConnectedIds( ids );
			check.True( ids.Contains( ghost ), "the simulated owner is listed" );
			check.True( me is null || ids.Contains( me.Id ), "and so is the local player" );
		}
		finally
		{
			SurfaceOwners.Clear();
			root.Destroy();
		}
		check.True( SurfaceOwners.IsEmpty(), "the seam ends empty" );
		return check.Result();
	}
}
