using System.Text.Json.Nodes;

/// <summary>Read the initial and updated appearance through native GameObject snapshots.
/// A late reader receives the latest snapshot alone. Network delivery needs a separate client.</summary>
public static class CircuitScreenAppearanceTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var text = (CircuitTextScreen)rig.Spawn( "display.text_screen" );
			var digital = (CircuitDigitalScreen)rig.Spawn( "display.digital_screen" );
			var textSends = text.Sends;
			var pictureSends = digital.Sends;
			text.Colour = Color.Red;
			text.TextSize = 23;
			digital.Width = 92;
			var initialText = text.GameObject.Serialize();
			var initialPanel = digital.GameObject.Serialize();
			ReadAppearance( check, rig, initialText, initialPanel, Color.Red, 23, 92 );

			text.Colour = Color.Blue;
			text.TextSize = 200;
			digital.Width = 2;
			check.Equal( 64f, text.TextSize, "the host clamps the font before serialization" );
			check.Equal( 8f, digital.Width, "the host clamps the width before serialization" );
			check.Equal( textSends, text.Sends, "an appearance change needs no new text send" );
			check.Equal( pictureSends, digital.Sends, "a resize needs no new picture send" );
			var latestText = text.GameObject.Serialize();
			var latestPanel = digital.GameObject.Serialize();
			ReadAppearance( check, rig, latestText, latestPanel, Color.Blue, 64, 8 );
			// A separate late reader must not need the initial settings or the original objects.
			text.Colour = Color.White;
			text.TextSize = 16;
			digital.Width = 48;
			ReadAppearance( check, rig, latestText, latestPanel, Color.Blue, 64, 8 );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static void ReadAppearance( CircuitCheck check, CircuitTestRig rig, JsonObject source, JsonObject display,
		Color colour, float size, float width )
	{
		var complete = source["Components"].AsArray().Any( x => x["Colour"] is not null && x["TextSize"] is not null )
			&& display["Components"].AsArray().Any( x => x["Width"] is not null );
		check.True( complete, "the snapshot includes inherited text settings and digital width" );
		if ( !complete ) return;

		GameObject label;
		GameObject grid;
		using ( Game.ActiveScene.BatchGroup() )
		{
			label = ReadRoot( rig, source );
			grid = ReadRoot( rig, display );
		}

		var text = label.GetComponent<CircuitTextScreen>( true );
		var panel = grid.GetComponent<CircuitDigitalScreen>( true );
		check.True( text.IsValid() && panel.IsValid(), "the native read restored both screen components" );
		if ( !text.IsValid() || !panel.IsValid() ) return;
		check.True( text.Colour == colour, "the latest colour is restored" );
		check.Equal( size, text.TextSize, "the latest text size is restored" );
		check.Equal( width, panel.Width, "the latest digital width is restored" );
	}

	static GameObject ReadRoot( CircuitTestRig rig, JsonObject snapshot )
	{
		// These rig roots contain only the screen, with no children or cross-object references.
		// Give each read distinct typed ids, leaving the retained snapshot intact.
		var obj = snapshot.DeepClone().AsObject();
		obj["__guid"] = JsonValue.Create( Guid.NewGuid() );
		foreach ( var component in obj["Components"].AsArray() )
			component["__guid"] = JsonValue.Create( Guid.NewGuid() );
		obj["Enabled"] = false;
		var root = rig.Keep( new GameObject( false ) );
		root.Deserialize( obj, new GameObject.DeserializeOptions { DisableScripts = true } );
		return root;
	}
}
