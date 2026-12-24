using Sandbox.UI;

/// <summary>Registry changes must reach an already-open tab and replace stale drafts.</summary>
public static class CircuitExtensionMenuTests
{
	public static string Run()
	{
		const string id = "fixture.relay";
		var check = new CircuitCheck();
		var tab = new CircuitTab();
		var place = new CircuitPlacer( false );
		var sheet = new CircuitCatalogSheet( place, true );
		var factory = new CircuitCatalogFactory();
		CircuitCatalogEntry registered = null;
		try
		{
			var search = tab.Descendants.OfType<TextEntry>().First();
			search.Text = "fixturecontact";
			tab.Tick();
			if ( !CircuitExtensions.Register( 1, id, "Fixture relay", "Extra devices", "cable",
				"circuit/field/button.vmdl", factory.CreateButton, () => new CircuitButtonDraft(), "fixturecontact" ) )
				return "extension registration failed";
			registered = CircuitExtensions.Find( id );
			check.True( CircuitField.PathFor( id ) is null && CircuitField.Resolve( CircuitLooks.Metadata( id ) ) is null, "extension cannot borrow built-in resolver" );
			tab.Tick();
			check.Equal( 1, tab.Descendants.OfType<Label>().Count( x => x.HasClass( "ct-name" ) && x.Text == "Fixture relay" ), "registered row on existing search" );
			check.True( tab.Descendants.OfType<Label>().Any( x => x.HasClass( "ct-section" ) && x.Text == "Extra devices" ), "extension category" );
			place.Choose( id );
			sheet.Tick();
			check.Equal( 1, sheet.Descendants.OfType<UISheet>().Count( x => x.HasClass( "part-fields" ) ), "settings sheet" );
			check.True( !sheet.Descendants.Any( x => x.HasClass( "circuit-district" ) ), "single model" );
			var draft = CircuitPartSettings.For( place ) as CircuitButtonDraft;
			if ( draft is null ) return "extension draft missing";
			draft.OnValue = 3f;
			var saved = place.Settings;
			check.True( !string.IsNullOrEmpty( saved ), "active draft wrote settings" );
			var direct = new CircuitPlacer( false );
			direct.Choose( id );
			direct.Settings = saved;
			var builtin = new CircuitPlacer( false );
			builtin.Settings = saved;
			var original = CircuitPartSettings.For( builtin ) as CircuitButtonDraft;
			check.True( CircuitExtensions.Unregister( registered ), "unregister" );
			tab.Tick();
			sheet.Tick();
			check.True( !tab.Descendants.OfType<Label>().Any( x => x.Text == "Fixture relay" ), "retired row" );
			check.True( place.Chosen is null && !sheet.Descendants.OfType<UISheet>().Any(), "retired settings" );
			draft.OnValue = 7f;
			check.Equal( saved, place.Settings, "retired draft cannot write" );
			check.Equal( 1f, draft.OnValue, "retired draft cannot read old settings" );

			if ( !CircuitExtensions.Register( 1, id, "Replacement relay", "Extra devices", "cable",
				"circuit/field/button.vmdl", factory.CreateButton, () => new CircuitButtonDraft(), "fixturecontact" ) )
				return "replacement registration failed";
			registered = CircuitExtensions.Find( id );
			// No access to direct between retirement and replacement. The same-ID
			// selection must notice a changed handle even without an intermediate tick.
			direct.Choose( id );
			check.True( direct.Chosen == registered && direct.Settings is null, "same ID selects fresh defaults" );
			// The open tab can rebuild without another Choose call.
			sheet.Tick();
			check.True( place.Settings is null && place.Chosen == registered, "open settings discard revoked payload" );
			var next = CircuitPartSettings.For( place ) as CircuitButtonDraft;
			if ( next is null || original is null ) return "replacement or built-in draft missing";
			check.Equal( 1f, next.OnValue, "replacement default" );
			next.OnValue = 11f;
			draft.OnValue = 12f;
			check.Equal( 1f, draft.OnValue, "obsolete draft cannot read replacement values" );
			check.Equal( 11f, next.OnValue, "obsolete draft cannot edit replacement" );
			place.Choose( id );
			check.Equal( 11f, next.OnValue, "reselecting current registration preserves its settings" );
			check.Equal( saved, builtin.Settings, "registry churn leaves other selections intact" );
			original.OnValue = 4f;
			check.Equal( 4f, original.OnValue, "unrelated draft remains writable" );
		}
		finally
		{
			CircuitExtensions.Unregister( registered );
			sheet.Delete( true );
			tab.Delete( true );
		}
		return check.Result();
	}
}
