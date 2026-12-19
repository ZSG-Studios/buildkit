/// <summary>
/// Roots on their way out are out of reach: an area copy leaves out roots waiting in Blueprint's removal
/// queue and roots another addon's queue flagged NotSaved, a connected copy aimed at one is refused, and
/// a connected copy doesn't follow a weld through one to what lies beyond it.
/// </summary>
public static class BlueprintSelectPendingTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 8 );
		try
		{
			// Area: six props, two waiting in Blueprint's queue and one flagged by another addon's.
			var props = new List<GameObject>();
			for ( var i = 0; i < 6; i++ ) props.Add( world.Prop( new Vector3( 60f * i, 0f, 0f ), "pending_prop" ) );
			check.Equal( null, world.CopyArea( new Vector3( 150f, 0f, 0f ), 500f, false ), "the area copies" );
			check.Equal( 6, world.LastCount, "with all six" );

			BlueprintRemoval.Take( new[] { props[1], props[2] }, world.Caller.Id, null, 64 );
			props[3].Flags |= GameObjectFlags.NotSaved;
			check.True( BlueprintSelector.IsLeaving( props[1] ) && BlueprintSelector.IsLeaving( props[3] ), "both kinds count as leaving" );
			check.True( !BlueprintSelector.IsLeaving( props[0] ), "an ordinary prop doesn't" );

			check.Equal( null, world.CopyArea( new Vector3( 150f, 0f, 0f ), 500f, false ), "the area copies again" );
			check.Equal( 3, world.LastCount, "without the three on their way out" );

			check.Equal( "blueprint.refuse.no_target", world.Copy( props[2] ), "a copy aimed at a pending root is refused" );
			check.Equal( "blueprint.refuse.no_target", world.Copy( props[3] ), "and at a NotSaved one" );

			// Connected: a - p - c welded in a chain, p pending: the copy from a stops at a.
			var a = world.Prop( new Vector3( 0f, 300f, 0f ), "pending_chain" );
			var p = world.Prop( new Vector3( 60f, 300f, 0f ), "pending_chain" );
			var c = world.Prop( new Vector3( 120f, 300f, 0f ), "pending_chain" );
			world.Weld( a, p );
			world.Weld( p, c );
			check.Equal( null, world.Copy( a ), "the chain copies" );
			check.Equal( 3, world.LastCount, "all three while nothing is leaving" );

			BlueprintRemoval.Take( new[] { p }, world.Caller.Id, null, 64 );
			check.Equal( null, world.Copy( a ), "the chain copies again" );
			check.Equal( 1, world.LastCount, "only a: the weld through the pending root isn't followed" );

			var links = BlueprintSelector.JointLinks( Game.ActiveScene );
			check.True( !links.ContainsKey( p ), "the joint index leaves out joints of a pending root" );
		}
		finally
		{
			BlueprintRemoval.Flush();
			world.Clean();
		}

		return check.Result();
	}
}
