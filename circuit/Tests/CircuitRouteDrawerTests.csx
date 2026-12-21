/// <summary>Held Wire uses current source identities and per-link palette entries.</summary>
public static class CircuitRouteDrawerTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var source = new GameObject( false, "wire_test_late_source" );
		var target = new GameObject( false, "wire_test_painted_target" );
		var state = CircuitWireRegistry.State();
		var initial = state.Ids.Count;
		var id = source.Id.ToString( "N" );
		try
		{
			var encoded = new List<string>();
			for ( int i = 0; i < 10; i++ ) encoded.Add( id + ":" + i );
			var value = string.Join( " ", encoded );
			var ink = new CircuitWireInk();
			ink.Read( value, true );
			if ( ink.Sources.Count != 10 ) return "expected ten paints from a common source";
			for ( int i = 0; i < 10; i++ )
			{
				check.Equal( source.Id, ink.Sources[i].Source, "same endpoint" );
				check.Equal( i, ink.Sources[i].Paint, "each wire keeps its paint" );
			}
			var first = ink.Sources[0];
			ink.Read( value, true );
			check.True( first == ink.Sources[0], "unchanged sync data reuses parsed entries" );
			ink.Read( id + ":x " + id + ":10 bad " + id + ":6", true );
			check.Equal( 1, ink.Sources.Count, "skip bad paint records" );
			ink.Read( source.Id.ToString(), false );
			if ( ink.Sources.Count != 1 ) return "legacy source missing";
			check.Equal( CircuitLook.Accent, CircuitRoute.Colour( ink.Sources[0].Paint ), "plain link keeps accent" );
			check.Equal( null, CircuitWireRegistry.Find( ink.Sources[0].Source ), "source has not arrived" );

			var a = CircuitCatalog.Find( "gate.add" ).Create( source );
			var b = CircuitCatalog.Find( "gate.add" ).Create( target );
			a.CatalogId = "gate.add";
			b.CatalogId = "gate.add";
			source.Enabled = true;
			target.Enabled = true;
			CircuitWireRegistry.Register( a );
			check.Equal( initial + 2, state.Ids.Count, "no duplicate registration" );
			check.True( CircuitWireRegistry.Find( ink.Sources[0].Source ) == source, "late source resolves without a reparse" );
			b.WirePaints = value;
			check.True( !state.Ink.ContainsKey( target.Id ), "registration does not draw or parse" );
			CircuitWireDrawer.DrawHeld( null );
			check.True( !state.Ink.ContainsKey( target.Id ), "no drawing without a scene" );
			state.Ink[target.Id] = ink;
			source.Enabled = false;
			check.Equal( target.Id, state.Ids[state.Index[target.Id]], "remaining target survives compact removal" );
			target.Enabled = false;
			check.True( !state.Ink.ContainsKey( target.Id ) && !state.Index.ContainsKey( target.Id ), "target releases cached ids" );
			check.Equal( initial, state.Ids.Count, "registry size restored" );
		}
		finally
		{
			target.DestroyImmediate();
			source.DestroyImmediate();
		}
		return check.Result();
	}
}
