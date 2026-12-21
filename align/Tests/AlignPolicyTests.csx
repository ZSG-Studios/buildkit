/// <summary>
/// <see cref="AlignPolicy.Reset"/> puts every limit back to the defaults a new policy has, so a host
/// game or a test can undo its changes in one call.
/// </summary>
public static class AlignPolicyTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var defaults = new AlignPolicy();
		var policy = new AlignPolicy
		{
			MaxConstructs = 1,
			MaxReach = 2f,
			BoundsSlack = 3f,
			MaxMoveDistance = 4f,
			MaxOffset = 5f,
			MinGrid = 6f,
			MaxGrid = 7f,
			MaxUndoMarkers = 8,
			MaxUndoMarkersTotal = 10,
			MaxRequestsPerSecond = 9,
			MaxRequestsPerTickTotal = 11,
		};

		policy.Reset();
		check.Equal( defaults.MaxConstructs, policy.MaxConstructs, "Reset restores MaxConstructs" );
		check.Near( defaults.MaxReach, policy.MaxReach, 0.0001f, "Reset restores MaxReach" );
		check.Near( defaults.BoundsSlack, policy.BoundsSlack, 0.0001f, "Reset restores BoundsSlack" );
		check.Near( defaults.MaxMoveDistance, policy.MaxMoveDistance, 0.0001f, "Reset restores MaxMoveDistance" );
		check.Near( defaults.MaxOffset, policy.MaxOffset, 0.0001f, "Reset restores MaxOffset" );
		check.Near( defaults.MinGrid, policy.MinGrid, 0.0001f, "Reset restores MinGrid" );
		check.Near( defaults.MaxGrid, policy.MaxGrid, 0.0001f, "Reset restores MaxGrid" );
		check.Equal( defaults.MaxUndoMarkers, policy.MaxUndoMarkers, "Reset restores MaxUndoMarkers" );
		check.Equal( defaults.MaxUndoMarkersTotal, policy.MaxUndoMarkersTotal, "Reset restores MaxUndoMarkersTotal" );
		check.Equal( defaults.MaxRequestsPerSecond, policy.MaxRequestsPerSecond, "Reset restores MaxRequestsPerSecond" );
		check.Equal( defaults.MaxRequestsPerTickTotal, policy.MaxRequestsPerTickTotal, "Reset restores MaxRequestsPerTickTotal" );

		// The documented defaults.
		check.Equal( 32, policy.MaxConstructs, "32 constructs" );
		check.Near( 1024f, policy.MaxReach, 0.0001f, "1024 reach" );
		check.Equal( 512f, policy.MaxMoveDistance, "one action displacement" );
		check.Equal( 512f, policy.MaxOffset, "per-axis offset" );
		policy.MaxOffset = 4096f;
		check.Equal( 512f, policy.OffsetCap, "permissive policy cannot expand player offsets" );
		policy.MaxOffset = float.NaN;
		check.Equal( 0f, policy.OffsetCap, "non-finite offset cap fails closed" );
		check.Equal( 64f, policy.MaxGrid, "snap spacing" );
		check.True( !policy.InReach( new Vector3( float.NaN, 0, 0 ), Vector3.Zero ), "invalid eye refused" );
		policy.MaxReach = 4f;
		check.True( !policy.InReach( Vector3.Zero, Vector3.Forward * 5f ), "stricter reach wins" );
		policy.Reset();
		check.Equal( 128, policy.MaxUndoMarkers, "128 undo markers" );
		check.Equal( 4096, policy.MaxUndoMarkersTotal, "4096 undo markers server-wide" );
		check.Equal( 10, policy.MaxRequestsPerSecond, "10 requests per second" );
		check.Equal( 8, policy.MaxRequestsPerTickTotal, "8 requests per step server-wide" );

		// The list cap follows MaxConstructs but never passes what the owner's copy can show.
		check.Equal( 32, policy.ConstructCap, "the cap is MaxConstructs" );
		policy.MaxConstructs = 100000;
		check.Equal( AlignConstructCodec.MaxItems, policy.ConstructCap, "a huge MaxConstructs stops at the codec's MaxItems" );
		policy.MaxConstructs = -5;
		check.Equal( 0, policy.ConstructCap, "a negative MaxConstructs allows nothing" );

		return check.Result();
	}
}
