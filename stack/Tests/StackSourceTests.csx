/// <summary>
/// StackSource finds the prop behind a hit and turns down everything that can't be stacked.
/// </summary>
public static class StackSourceTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var prop = StackFixture.Prop();
		var child = new GameObject( true, "stack_test_child" );
		child.Parent = prop;
		var plain = new GameObject( true, "stack_test_plain" );
		var world = StackFixture.Prop( StackFixture.Origin + Vector3.Forward * 200, Rotation.Identity );
		world.Tags.Add( "world" );
		var player = StackFixture.Prop( StackFixture.Origin + Vector3.Forward * 400, Rotation.Identity );
		player.Tags.Add( "player" );
		var noModel = new GameObject( true, "stack_test_nomodel" );
		noModel.AddComponent<Prop>();

		try
		{
			check.Equal( null, StackSource.Find( null ), "null hit" );
			check.Equal( prop, StackSource.Find( prop ), "a prop is its own source" );
			check.Equal( prop, StackSource.Find( child ), "a child of a prop finds the prop" );
			check.Equal( null, StackSource.Find( plain ), "an object without a prop" );
			check.Equal( null, StackSource.Find( world ), "the world" );
			check.Equal( null, StackSource.Find( player ), "a player" );
			check.Equal( null, StackSource.Find( noModel ), "a prop without a model" );
			check.Near( Model.Cube.Bounds.Size, StackSource.Bounds( prop ).Size, 0.01f, "bounds are the model's" );
		}
		finally
		{
			StackFixture.Destroy( new[] { prop, plain, world, player, noModel } );
		}

		return check.Result();
	}
}
