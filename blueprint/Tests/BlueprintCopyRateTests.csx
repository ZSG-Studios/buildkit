/// <summary>
/// Copies cost the host by the object: all players' copies together serialize at most
/// CopyObjectsPerSecondTotal root objects a second (a copy as big as MaxObjects always fits a full
/// allowance), and connected copies share one index of the scene's joints, built again when the
/// scene's joint count changes or the index is a second old, not once per copy.
/// </summary>
public static class BlueprintCopyRateTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -13 );
		var policy = BlueprintPolicy.Current();
		var scene = Game.ActiveScene;
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			world.Weld( a, b );
			// An excluded weld still contributes to the raw count used to validate a warm cache.
			var excluded = world.Prop( new Vector3( -120f, 0f, 0f ) );
			world.Weld( world.Prop( new Vector3( -180f, 0f, 0f ) ), excluded );
			excluded.Flags |= GameObjectFlags.NotSaved;

			// The objects rate: a fresh runner's allowance is full, two 2-root copies don't fit in 3.
			BlueprintPasteDriver.StopAll( scene );
			policy.CopyObjectsPerSecondTotal = 3;
			policy.MaxObjects = 3;
			check.Equal( null, world.Copy( a ), "a two-root copy fits the allowance" );
			check.Equal( 2, world.LastCount, "with both roots" );
			check.Equal( "blueprint.refuse.server_busy", world.Copy( a ), "a second one within the second doesn't" );
			policy.MaxObjects = 1;
			check.Equal( "blueprint.refuse.too_many", world.Copy( a ), "the object limit is checked before the rate" );
			policy.MaxObjects = 500;
			policy.CopyObjectsPerSecondTotal = 0;
			check.Equal( null, world.Copy( a ), "with no rate copies follow each other" );

			// The joint index is shared between copies.
			var driver = BlueprintPasteDriver.For( scene );
			var builds = driver.JointLinkBuilds;
			check.True( !driver.JointLinks().ContainsKey( excluded ), "excluded joint adds no adjacency" );
			check.Equal( null, world.Copy( a ), "a connected copy" );
			check.Equal( null, world.Copy( b ), "and another" );
			check.Equal( builds, driver.JointLinkBuilds, "share the runner's joint index" );
			check.True( builds >= 1, "which was built once" );

			// A new joint changes the scene's joint count: the next copy builds the index again and follows it.
			var c = world.Prop( new Vector3( 120f, 0f, 0f ) );
			var added = world.Weld( b, c );
			check.Equal( null, world.Copy( a ), "a copy after a new weld" );
			check.Equal( 3, world.LastCount, "follows the new weld" );
			check.Equal( builds + 1, driver.JointLinkBuilds, "with one new index" );

			added.GameObject.DestroyImmediate();
			var remaining = driver.JointLinks();
			check.Equal( builds + 2, driver.JointLinkBuilds, "removing a joint invalidates immediately" );
			check.True( !remaining.ContainsKey( c ) && !remaining[b].Contains( c ), "both directions removed" );
			check.True( remaining[a].Contains( b ) && remaining[b].Contains( a ), "original weld remains bidirectional" );
			check.True( driver.JointLinks() == remaining, "filtered joint does not force repeated builds" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
