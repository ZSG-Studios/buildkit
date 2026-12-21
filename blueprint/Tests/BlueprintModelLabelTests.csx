/// <summary>
/// The renderer-only box used by the Blueprint test world is a real copy/paste input.
/// Its saved placeholder must not become the name of every subsequent copy.
/// </summary>
public static class BlueprintModelLabelTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 2 );
		try
		{
			var owner = world.Caller;
			var steam = owner.SteamId.ToString();
			var prefix = steam.Length == 17 ? "[" + steam + "] " : "";
			const string model = "models/dev/box.vmdl";
			const string custom = "blueprint_test_prop Storage GPS";
			check.Equal( prefix + custom, BlueprintOwners.HierarchyName( owner, custom, model ), "preserve similar custom names" );
			check.Equal( prefix + "Box", BlueprintOwners.HierarchyName( owner, prefix + "blueprint_test_loose", model ), "loose placeholder with prefix" );
			check.Equal( prefix + "Wooden Crate", BlueprintOwners.HierarchyName( owner, "blueprint_test_prop", "models/wooden_crate.vmdl" ), "use the supplied model, not a fixed label" );

			var source = world.Prop( Vector3.Zero, "blueprint_test_prop" );
			check.True( !source.GetComponent<Prop>( true ).IsValid(), "renderer-only fixture" );
			var initialModel = source.GetComponent<ModelRenderer>( true )?.Model?.Name;
			check.Equal( model, initialModel, "same model as the recorded hierarchy" );
			check.Equal( prefix + "Box", BlueprintOwners.HierarchyName( owner, "Prop", root: source ), "generic renderer-only prop" );
			for ( int step = 1; step <= 3; step++ )
			{
				var original = source.Name;
				check.Equal( null, world.Copy( source ), "copy " + step );
				var roots = world.PasteNow( new Vector3( 0f, 0f, step * 160f ) );
				check.Equal( 1, roots.Count, "paste " + step );
				if ( roots.Count != 1 ) break;
				check.Equal( original, source.Name, "do not rename the original" );
				source = roots[0];
				check.Equal( prefix + "Box", source.Name, "one owner and the model label on paste " + step );
				check.Equal( initialModel, source.GetComponent<ModelRenderer>( true )?.Model?.Name, "same model after paste" );
				check.True( source.GetComponent<Ownable>( true )?.Owner == owner, "same owner as the label" );
			}
		}
		finally
		{
			world.Clean();
		}
		return check.Result();
	}
}
