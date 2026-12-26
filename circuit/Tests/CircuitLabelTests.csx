/// <summary>Device names are display data. Renaming never changes wiring or object identity.</summary>
public static class CircuitLabelTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		check.Equal( "", CircuitComponent.CleanLabel( null ), "No label" );
		check.Equal( "North gate", CircuitComponent.CleanLabel( "  #North\n\t <gate>  " ), "Plain single line" );
		var limit = "123456789012345678901234567890123456789012345678";
		check.Equal( limit, CircuitComponent.CleanLabel( limit + "extra" ), "Length cap" );
		var prefix = limit.Substring( 0, 47 );
		check.Equal( prefix, CircuitComponent.CleanLabel( prefix + "🌐" ), "No split surrogate" );

		var rig = new CircuitTestRig();
		try
		{
			var gate = rig.Spawn( "gate.add", new Vector3( 0, 0, 640 ) );
			var peer = rig.Spawn( "gate.negate", new Vector3( 0, 60, 640 ) );
			var chip = rig.Spawn( "chip", new Vector3( 0, 120, 640 ) );
			var camera = rig.Spawn( "display.camera", new Vector3( 0, 180, 640 ) );
			check.True( rig.Wire( gate, "Out", peer, "A" ) is null, "Connect the named pair" );
			var ids = new HashSet<string>();
			foreach ( var part in new CircuitComponent[] { gate, peer, chip, camera } )
			{
				var draft = CircuitCatalogSheet.LiveDraft( part );
				check.True( draft is not null && draft.Entry == part.CatalogId, "Wire can name fixed gates, chips and configurable parts" );
				check.True( draft is not null && CircuitCatalogSheet.HasLiveFields( draft ), "every part offers its tag colour" );
				// A part with no settings of its own carries the tag colour and nothing else: no wires, no chip source.
				var bare = draft is not null && CircuitPartSettings.For( draft ) is null;
				check.True( draft is not null && (!bare || System.Text.Json.Nodes.JsonNode.Parse( draft.Settings ).AsObject().Select( x => x.Key ).SequenceEqual( new[] { "TagColor" } )),
					"label-only devices carry nothing but the tag colour: " + part.CatalogId );
				check.True( part != chip || bare, "the chip is label-only, so its source stays out of the draft" );
				var revision = part.WireRevision;
				var ends = part.WireEnds;
				part.WireLabel = "  North   gate ";
				check.Equal( "North gate", part.WireLabel, "Normalize assigned labels" );
				check.Equal( part.GameObject.Id.ToString( "D" ), part.WireUUID, "Object UUID" );
				check.True( ids.Add( part.WireUUID ), "Equal labels retain distinct IDs" );
				check.True( part.WireRevision == revision && part.WireEnds == ends, "Topology unchanged" );
			}
			var scratch = new List<CircuitWireEnd>();
			var listing = CircuitWireTool.Listing( gate.WireEnds, "Out", false, scratch );
			check.True( listing != null && listing.Contains( "North gate [" + peer.WireUUID.Substring( 0, 8 ) + "]/A" ), "Named output peer" );
			peer.WireLabel = "";
			check.Equal( "gate.negate", CircuitWireTool.PartName( peer.WireUUID ), "Clear restores catalogue name" );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}
}
