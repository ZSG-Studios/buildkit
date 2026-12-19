using System.Text.Json.Nodes;

/// <summary>
/// Paste preparation gives every object a new id, keeps references between the pasted objects, and
/// clears references to anything else in the scene.
/// </summary>
public static class BlueprintSanitizerTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 6 );
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			var outsider = world.Prop( new Vector3( 0f, 200f, 0f ) );
			var inside = a.AddComponent<BlueprintTestGadget>();
			inside.Target = b;
			var outside = b.AddComponent<BlueprintTestGadget>();
			outside.Target = outsider;

			var origin = new Transform( a.WorldPosition );
			var objects = DuplicationData.CreateFromObjects( new[] { a, b }, origin ).Objects;
			var text = objects.ToJsonString();
			check.True( text.Contains( a.Id.ToString() ), "the copy holds a's id" );
			check.True( text.Contains( outsider.Id.ToString() ), "the copy references the outsider" );

			BlueprintSanitizer.Prepare( objects, Game.ActiveScene );
			var prepared = objects.ToJsonString();
			check.True( !prepared.Contains( a.Id.ToString() ), "a gets a new id" );
			check.True( !prepared.Contains( b.Id.ToString() ), "b gets a new id" );
			check.True( !prepared.Contains( outsider.Id.ToString() ), "the reference to the outsider is cleared" );

			// a's gadget still points at the new b
			var newB = objects[1] as JsonObject;
			var newBId = newB?["__guid"]?.ToString();
			check.True( !string.IsNullOrEmpty( newBId ) && newBId != b.Id.ToString(), "b's entry has a fresh id" );
			check.True( newBId is not null && prepared.Split( newBId ).Length - 1 >= 2, "a still refers to the new b" );

			BlueprintSanitizer.Prepare( null, Game.ActiveScene );
			check.True( true, "null objects are ignored" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
