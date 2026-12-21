/// <summary>Reuse the completed graph through a policy change. Only the measured size is cached.</summary>
public static class BlueprintCachedGroupCapTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 4 );
		var policy = BlueprintPolicy.Current();
		BlueprintPasteJob denied = null;
		BlueprintPasteJob allowed = null;
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 80f, 0f, 0f ) );
			world.Link( a, b );
			var origin = new Transform( a.WorldPosition );
			var data = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { a, b }, origin ), origin ) );
			check.True( data is not null && data.Count == 2 && data.TotalObjects == 4, "two roots and two link children" );
			if ( data is null ) return check.Result();

			var graph = BlueprintClusters.Find( data.Objects );
			check.True( graph.IsComplete && !graph.TooBig && graph.Groups.Count == 1 && graph.Largest == 4,
				"one completed four-object group" );
			if ( graph.Groups.Count != 1 ) return check.Result();
			var group = graph.Groups[0];
			var at = new Transform( world.Base + new Vector3( 0f, 0f, 400f ) );

			policy.MaxGroupObjects = 3;
			denied = new BlueprintPasteJob( Game.ActiveScene, world.Caller, data, at, true, true ) { Clusters = graph };
			check.Equal( "blueprint.refuse.group_too_big", denied.Prepare(), "cap three refuses the cached group" );
			check.True( denied.IsDone && denied.IsCancelled && denied.ReadObjects == 0 && denied.Roots.Count == 0 &&
				denied.Spawned == 0 && denied.Clusters == graph && graph.Largest == 4, "refusal reads nothing and retains the size" );

			policy.MaxGroupObjects = 4;
			allowed = new BlueprintPasteJob( Game.ActiveScene, world.Caller, data, at, true, true ) { Clusters = graph };
			check.Equal( null, allowed.Prepare(), "cap four accepts the same cached group" );
			check.True( allowed.Clusters == denied.Clusters && graph.Groups.Count == 1 && graph.Groups[0] == group &&
				graph.Largest == 4 && allowed.IsPrepared && allowed.ReadObjects == 4 && allowed.Roots.Count == 2,
				"the original group is reused and read whole" );
			if ( !allowed.IsPrepared || allowed.Roots.Count != 2 ) return check.Result();
			allowed.RunToEnd();
			check.True( allowed.IsDone && !allowed.IsCancelled && allowed.Spawned == 2, "both roots finish" );
			var left = allowed.Roots[0].GetComponentsInChildren<ManualLink>( true, true ).Single();
			var right = allowed.Roots[1].GetComponentsInChildren<ManualLink>( true, true ).Single();
			check.True( left.Body == right.GameObject && right.Body == left.GameObject, "both references stay within the new pair" );
		}
		finally
		{
			if ( denied is not null ) world.Track( denied.Roots );
			if ( allowed is not null ) world.Track( allowed.Roots );
			world.Clean();
		}
		return check.Result();
	}
}
