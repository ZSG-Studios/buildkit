using Sandbox.UI;

/// <summary>
/// The owner-side views run: the world drawing accepts every construct kind, and the settings sheet
/// lists the constructs, marks the source and target, and follows changes. (How they look is
/// checked by hand: see the README's "Not automated" list.)
/// </summary>
public static class AlignViewTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var holder = new GameObject( true, "align_test_view" );
		var tool = holder.AddComponent<AlignTool>( false );
		AlignConstructSheet sheet = null;
		try
		{
			var set = tool.Constructs;
			AlignTestScene.Add( set, AlignConstructKind.Point, Vector3.Zero, Vector3.Zero );
			AlignTestScene.Add( set, AlignConstructKind.Point, Vector3.One * 10, Vector3.Zero );
			AlignTestScene.Add( set, AlignConstructKind.Line, Vector3.Zero, Vector3.Up );
			AlignTestScene.Add( set, AlignConstructKind.Plane, Vector3.Zero, Vector3.Forward );
			set.AddPending( AlignPickMode.Midpoint, AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.Midpoint, null, Vector3.Up, Vector3.Zero ) );

			AlignConstructDraw.Draw( Game.ActiveScene, set, 0, 1 );
			AlignConstructDraw.Draw( null, set, 0, 1 );
			AlignConstructDraw.Draw( Game.ActiveScene, null, -1, -1 );
			check.True( true, "drawing every kind doesn't throw" );

			sheet = new AlignConstructSheet();
			sheet.Bind( tool );
			check.Equal( 4, Rows( sheet ).Count, "one row per construct" );
			check.True( Rows( sheet )[0].HasClass( "source" ), "the auto source is marked" );
			check.True( Rows( sheet )[1].HasClass( "target" ), "the auto target is marked" );

			tool.SourceSlot = 2;
			tool.TargetSlot = 1;
			sheet.Tick();
			check.True( Rows( sheet )[1].HasClass( "source" ), "the chosen source is marked after a change" );
			check.True( Rows( sheet )[0].HasClass( "target" ), "the chosen target is marked after a change" );

			set.RemoveAt( 3 );
			sheet.Tick();
			check.Equal( 3, Rows( sheet ).Count, "rows follow the list" );

			set.Clear();
			sheet.Tick();
			check.Equal( 0, Rows( sheet ).Count, "no rows when empty" );

			check.Equal( "#align.kind.plane", AlignConstructNames.Kind( AlignConstructKind.Plane ), "kind phrase" );
			check.Equal( "#align.pick.attachment", AlignConstructNames.Pick( AlignPickMode.Attachment ), "pick phrase" );
		}
		finally
		{
			sheet?.Delete( true );
			holder.DestroyImmediate();
		}

		return check.Result();
	}

	static List<Panel> Rows( Panel sheet ) => sheet.Descendants.Where( x => x.HasClass( "align-row" ) ).ToList();
}
