/// <summary>
/// Copy a copy twice. A solo host can check duplicate removal but cannot impersonate other players.
/// </summary>
public static class BlueprintHierarchyNameTests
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
			const string label = "[Storage] Wooden Crate";
			check.Equal( label, BlueprintOwners.HierarchyName( null, label ), "no invented owner" );
			check.Equal( prefix + "Wooden Crate", BlueprintOwners.HierarchyName( owner, "Prop", "models/wooden_crate.vmdl" ), "generic props use the model" );
			check.Equal( prefix + "GPS iPanel Case", BlueprintOwners.HierarchyName( owner, "GameObject", "models/GPS_iPanel_case.vmdl_c" ), "model labels preserve acronyms and mixed case" );
			check.Equal( prefix + "my GPS_case", BlueprintOwners.HierarchyName( owner, "my GPS_case", "models/wooden_crate.vmdl" ), "custom labels keep their original spelling" );
			check.Equal( prefix + "Expression Chip", BlueprintOwners.HierarchyName( owner, "circuit_chip" ), "legacy chip name" );
			check.Equal( prefix + label, BlueprintOwners.HierarchyName( owner, prefix + prefix + label ), "keep custom brackets, discard duplicate ownership" );

			// With three real connections the same name passes from A to B to C.
			// Only derive strings here. Never execute actions or change saves for another player.
			var name = label;
			foreach ( var player in Connection.All.Where( c => c.SteamId.ToString().Length == 17 ).Take( 3 ) )
			{
				name = BlueprintOwners.HierarchyName( player, name );
				check.Equal( "[" + player.SteamId.ToString() + "] " + label, name, "only the latest owner's prefix remains" );
			}

			// Only the disposable object's label is foreign. All requests use the real local caller.
			var oldDigits = steam == "11111111111111111" ? "22222222222222222" : "11111111111111111";
			var oldName = "[" + oldDigits + "] " + label;
			var source = world.Prop( Vector3.Zero, oldName );
			check.Equal( oldName, source.Name, "the first copy starts with another numeric owner prefix" );
			for ( int step = 1; step <= 3; step++ )
			{
				var before = source.Name;
				check.Equal( null, world.Copy( source ), "copy " + step );
				var roots = world.PasteNow( new Vector3( 0f, 0f, 160f * step ) );
				check.Equal( 1, roots.Count, "paste " + step );
				if ( roots.Count != 1 ) break;
				check.Equal( before, source.Name, "copy keeps the original name" );
				source = roots[0];
				check.Equal( prefix + label, source.Name, step == 1 ? "first paste replaces the foreign prefix" : "no duplicate owner on paste " + step );
				check.True( source.GetComponent<Ownable>( true )?.Owner == owner, "the label matches actual ownership" );
			}
		}
		finally
		{
			world.Clean();
		}
		return check.Result();
	}
}
