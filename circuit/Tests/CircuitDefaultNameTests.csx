/// <summary>
/// Copying, Blueprints, restyling and saving leave an untagged part untagged, so it keeps showing its
/// default name, and keep a tag and colour the player chose.
/// </summary>
public static class CircuitDefaultNameTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new BuildkitRig( 7 );
		var spare = new List<GameObject>();
		try
		{
			var plain = rig.Circuit( "input.button", Vector3.Zero, "bk_name_plain" );
			var tagged = rig.Circuit( "input.button", new Vector3( 80f, 0f, 0f ), "bk_name_tagged" );
			tagged.WireLabel = "Front gate";
			tagged.TagColor = Color.Red;
			Untagged( check, plain, "placed" );

			var copy = plain.GameObject.Clone();
			spare.Add( copy );
			Untagged( check, copy.Components.Get<CircuitComponent>(), "copied" );
			// A clone lies on its original, where it would stand in the way of the Blueprint copy.
			copy.DestroyImmediate();
			copy = tagged.GameObject.Clone();
			spare.Add( copy );
			Tagged( check, copy.Components.Get<CircuitComponent>(), "copied" );
			copy.DestroyImmediate();

			Untagged( check, Paste( check, rig, plain, new Vector3( 0f, 0f, 400f ), "bk_name_plain" ), "pasted from a Blueprint" );
			Tagged( check, Paste( check, rig, tagged, new Vector3( 200f, 0f, 400f ), "bk_name_tagged" ), "pasted from a Blueprint" );

			Restyle( check, plain );
			Untagged( check, plain, "restyled" );
			Restyle( check, tagged );
			Tagged( check, tagged, "restyled" );

			Untagged( check, Reload( spare, plain.GameObject ), "saved and loaded" );
			Tagged( check, Reload( spare, tagged.GameObject ), "saved and loaded" );
		}
		finally
		{
			foreach ( var go in spare ) if ( go.IsValid() ) go.Destroy();
			rig.Clean();
		}
		return check.Result();
	}

	static void Untagged( CircuitCheck check, CircuitComponent part, string how )
	{
		check.True( part.IsValid(), how + " part exists" );
		if ( !part.IsValid() ) return;
		check.Equal( "", part.WireLabel, how + " writes no tag" );
		check.True( part.TagColor.a <= 0, how + " chooses no tag colour" );
		check.Equal( "Button", CircuitLabelScreens.DefaultName( part ), how + " keeps its default name" );
	}

	static void Tagged( CircuitCheck check, CircuitComponent part, string how )
	{
		check.True( part.IsValid(), how + " tagged part exists" );
		if ( !part.IsValid() ) return;
		check.Equal( "Front gate", part.WireLabel, how + " keeps the typed tag" );
		check.Equal( Color.Red, part.TagColor, how + " keeps the chosen colour" );
	}

	static CircuitComponent Paste( CircuitCheck check, BuildkitRig rig, CircuitComponent from, Vector3 to, string name )
	{
		check.True( rig.Copy( from.GameObject ) is not null, name + " copy: " + rig.LastReason );
		return BuildkitRig.CircuitOn( rig.Paste( to ), name );
	}

	static void Restyle( CircuitCheck check, CircuitComponent part )
	{
		var look = CircuitLooks.Find( part.CatalogId, 2 )?.Model();
		var renderer = part.GameObject.GetComponent<ModelRenderer>();
		check.True( look is not null && renderer.IsValid(), "a second finish exists" );
		if ( look is not null && renderer.IsValid() ) renderer.Model = look;
	}

	// What a saved scene does: write the object out, then build it again from the text alone.
	static CircuitComponent Reload( List<GameObject> spare, GameObject from )
	{
		var saved = from.Serialize().ToJsonString();
		from.DestroyImmediate();
		var loaded = new GameObject( false, "bk_name_loaded" );
		spare.Add( loaded );
		loaded.Deserialize( System.Text.Json.Nodes.JsonNode.Parse( saved ).AsObject() );
		loaded.Enabled = true;
		return loaded.Components.Get<CircuitComponent>( FindMode.EverythingInSelf );
	}
}
