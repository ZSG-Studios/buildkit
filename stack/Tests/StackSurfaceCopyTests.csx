using System.Text.Json.Nodes;

/// <summary>
/// A copy keeps the original's Surface look when "Copy material" is on. Surface is reached by type name,
/// as Stack itself does; Buildkit Play has it loaded.
/// </summary>
public static class StackSurfaceCopyTests
{
	const string Look = "{\"all\":{\"roughness\":0.5}}";

	public static string Run()
	{
		var check = new StackCheck();
		var prop = StackFixture.Prop();
		var all = new List<GameObject>();

		try
		{
			var type = Game.TypeLibrary.GetType<Component>( "SurfaceState" );
			check.True( type is not null, "Surface is loaded" );
			if ( type is null ) return check.Result();

			var source = prop.Components.Create( type );
			source.DeserializeImmediately( new JsonObject { ["Look"] = Look } );
			check.Equal( Look, Saved( source ), "the source has a look" );

			var on = StackFixture.Request( 1 );
			on.CopyMaterial = true;
			var copied = StackFixture.Job( prop, on );
			StackFixture.Run( copied );
			all.AddRange( copied.Copies() );

			var carried = Find( copied.Copies()[0] );
			check.True( carried is not null, "the copy has the look component" );
			if ( carried is not null )
			{
				check.Equal( Look, Saved( carried ), "with the same look" );
				check.True( carried.Id != source.Id, "as its own component" );
			}

			var off = StackFixture.Job( prop, StackFixture.Request( 1 ) );
			StackFixture.Run( off );
			all.AddRange( off.Copies() );
			check.True( Find( off.Copies()[0] ) is null, "no look without Copy material" );
		}
		finally
		{
			StackFixture.Destroy( all );
			StackFixture.Destroy( prop );
		}

		return check.Result();
	}

	static string Saved( Component component ) => (component.Serialize() as JsonObject)?["Look"]?.ToString();

	static Component Find( GameObject go )
		=> go.Components.GetAll().FirstOrDefault( x => (x.Serialize() as JsonObject)?["__type"]?.ToString() == "SurfaceState" );
}
