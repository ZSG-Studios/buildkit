/// <summary>
/// Blueprint JSON is the Duplicator's own format plus the copy origin: it reads back with its objects,
/// bounds and origin, a plain dupe reads with no origin, and anything else is refused.
/// </summary>
public static class BlueprintDataTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 2 );
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 0f, 60f, 0f ) );
			var origin = new Transform( a.WorldPosition, Rotation.FromYaw( 90f ) );
			var dupe = DuplicationData.CreateFromObjects( new[] { a, b }, origin );

			var text = BlueprintData.Write( dupe, origin );
			var data = BlueprintData.Read( text );
			check.True( data is not null, "written blueprint JSON reads back" );
			if ( data is null ) return check.Result();

			check.Equal( 2, data.Count, "both objects are in it" );
			check.Equal( text, data.Text, "it keeps its text" );
			check.True( data.Origin is not null, "it has an origin" );
			check.Near( origin.Position, data.Origin.Value.Position, 0.01f, "the origin position survives" );
			check.Near( 90f, data.Origin.Value.Rotation.Angles().yaw, 0.01f, "the origin yaw survives" );
			check.Near( dupe.Bounds.Mins, data.Bounds.Mins, 0.01f, "the bounds survive" );
			check.True( data.Packages is not null, "packages are never null" );

			// Sandbox's own copy, as its Duplicator saves it, is a blueprint without an origin
			var plain = BlueprintData.Read( Json.Serialize( dupe ) );
			check.True( plain is not null, "a plain dupe reads" );
			check.True( plain is not null && plain.Origin is null, "a plain dupe has no origin" );
			check.Equal( 2, plain?.Count ?? 0, "a plain dupe keeps its objects" );

			// The Duplicator reads a blueprint as a dupe
			var spawner = DuplicatorSpawner.FromJson( text );
			check.True( spawner is not null, "the Duplicator accepts blueprint JSON" );

			var back = data.ToDuplication();
			check.Equal( 2, back.Objects.Count, "ToDuplication keeps the objects" );
			check.True( back.PreviewModels is not null, "ToDuplication has a preview list" );

			// The object total counts children too, at any depth, and skips entries that aren't objects.
			check.Equal( 2, data.TotalObjects, "two plain props are two objects in all" );
			var nested = BlueprintData.Read( "{\"Objects\":[{\"Children\":[{},{\"Children\":[{}]}]},{},5]}" );
			check.Equal( 3, nested?.Count ?? 0, "three root entries" );
			check.Equal( 5, nested?.TotalObjects ?? 0, "five objects in all, children included" );
			world.Link( a, b );
			var linked = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { a, b }, origin ), origin ) );
			check.Equal( 4, linked?.TotalObjects ?? 0, "a link pair adds its two child objects" );

			check.True( BlueprintData.Read( null ) is null, "null is not a blueprint" );
			check.True( BlueprintData.Read( "" ) is null, "empty text is not a blueprint" );
			check.True( BlueprintData.Read( "not json" ) is null, "garbage is not a blueprint" );
			check.True( BlueprintData.Read( "[1,2]" ) is null, "an array is not a blueprint" );
			check.True( BlueprintData.Read( "{\"Bounds\":null}" ) is null, "an object without Objects is not a blueprint" );
			check.True( BlueprintData.Read( "{\"Objects\":{}}" ) is null, "Objects must be an array" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
