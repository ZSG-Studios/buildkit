/// <summary>Names as players read them: no SteamID in front, a part by its tag or title, objects not renamed.</summary>
public static class CircuitNameTests
{
	public static string Run()
	{
		const string owned = "[76561198012345678] Camera";
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		try
		{
			check.Equal( "Camera", CircuitNames.Clean( owned ), "the owner's SteamID is not shown" );
			check.Equal( "[VIP] Door", CircuitNames.Clean( "[VIP] Door" ), "typed brackets stay" );
			check.Equal( "[12345] Box", CircuitNames.Clean( "[12345] Box" ), "a number that is no SteamID stays" );

			var thing = rig.Object( "name_thing" );
			thing.Name = owned;
			var value = CircuitValue.Of( thing );
			check.Equal( "Camera", value.ToString(), "a readout shows the clean name" );
			check.Equal( "Camera", value.Words(), "an object as text is its clean name" );
			check.Equal( owned, thing.Name, "the object keeps its name" );

			var part = rig.Spawn( "gate.negate" );
			part.GameObject.Name = owned;
			var title = CircuitNames.Of( part.GameObject );
			check.True( title.Length > 0 && !title.Contains( "7656" ) && title != "Camera", "a part is named by its title" );
			part.WireLabel = "Front";
			check.Equal( "Front", CircuitNames.Of( part.GameObject ), "and by its tag once it has one" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
