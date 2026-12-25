/// <summary>Refuses every toolgun selection, as a protection addon does for another player's prop.</summary>
public sealed class BlueprintTestRefuser : Component, IToolgunEvent
{
	public void OnToolgunSelect( IToolgunEvent.SelectEvent e ) => e.Cancelled = true;
}

/// <summary>A copy leaves a refused root out, with no joint or link to it, and is refused when nothing is left.</summary>
public static class BlueprintLeftOutTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -6 );
		try
		{
			var mine = world.Prop( Vector3.Zero );
			var theirs = world.Prop( new Vector3( 60f, 0f, 0f ) );
			theirs.AddComponent<BlueprintTestRefuser>();
			world.Link( mine, theirs );
			world.Weld( mine, theirs );

			check.Equal( null, world.Copy( mine ), "my half copies" );
			check.Equal( 1, world.LastCount, "without their prop" );
			check.True( world.LastText is not null && !world.LastText.Contains( "ManualLink" ), "no link to it" );
			check.True( world.LastText is not null && !world.LastText.Contains( "FixedJoint" ), "no weld to it" );

			check.Equal( "blueprint.refuse.not_yours", world.Copy( theirs ), "aimed at theirs it is refused" );
			theirs.Destroy();
			mine.AddComponent<BlueprintTestRefuser>();
			check.Equal( "blueprint.refuse.not_yours", world.CopyArea( Vector3.Zero, 200f, false ), "an area with nothing allowed is refused" );
		}
		finally { world.Clean(); }

		return check.Result();
	}
}
