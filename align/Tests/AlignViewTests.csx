using Sandbox.UI;

/// <summary>
/// The owner-side views: the world drawing makes the right lines, in the right colours, for every
/// construct kind and pending click, and the settings sheet lists the constructs, marks the source
/// and target, and follows changes. (How they look on screen is checked by hand: see the README's
/// "Not automated" list.)
/// </summary>
public static class AlignViewTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var holder = new GameObject( true, "align_test_view" );
		var anchor = new GameObject( true, "align_test_view_anchor" );
		var tool = holder.AddComponent<AlignTool>( false );
		AlignConstructSheet sheet = null;
		try
		{
			var set = tool.Constructs;
			var origin = new Vector3( 10, 20, 30 );
			AlignTestScene.Add( set, AlignConstructKind.Point, origin, Vector3.Zero );
			AlignTestScene.Add( set, AlignConstructKind.Point, Vector3.One * 10, Vector3.Zero );
			AlignTestScene.Add( set, AlignConstructKind.Line, origin, Vector3.Up );
			AlignTestScene.Add( set, AlignConstructKind.Plane, origin, Vector3.Forward );
			set.AddPending( AlignPickMode.Midpoint, AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.Midpoint, null, Vector3.Up, Vector3.Zero ) );

			CheckDrawing( check, set, origin );

			// A construct whose object has gone draws nothing.
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, anchor, Vector3.Zero, Vector3.Zero ) );
			var withAnchor = AlignConstructDraw.Segments( set, 0, 1 ).Count;
			anchor.DestroyImmediate();
			check.Equal( withAnchor - 3, AlignConstructDraw.Segments( set, 0, 1 ).Count, "a gone construct draws nothing" );
			set.RemoveAt( 4 );
			check.Equal( 0, AlignConstructDraw.Segments( null, 0, 1 ).Count, "no set, no lines" );

			// Drawing to the scene's overlay runs with these lines (and nothing for no scene).
			AlignConstructDraw.Draw( Game.ActiveScene, set, 0, 1 );
			AlignConstructDraw.Draw( null, set, 0, 1 );

			sheet = new AlignConstructSheet();
			sheet.Bind( tool );
			check.Equal( 4, Rows( sheet ).Count, "one row per construct" );
			check.True( Rows( sheet )[0].HasClass( "source" ), "the auto source is marked" );
			check.True( Rows( sheet )[1].HasClass( "target" ), "the auto target is marked" );

			// Buttons are Sandbox's themed UIButton: Average and Clear in the header, From, To and an
			// icon-only Remove (its phrase in the tooltip) on every row.
			var constructButtonCount = 0;
			foreach ( var section in sheet.Children )
			{
				if ( !section.HasClass( "align-header" ) && !section.HasClass( "align-list" ) ) continue;
				var buttons = section.Descendants.OfType<UIButton>().ToList();
				check.Equal( section.HasClass( "align-header" ) ? 2 : 4 * 3, buttons.Count, "construct section button count" );
				check.True( buttons.All( x => x.HasClass( "menu-control" ) ), "construct buttons have Sandbox's control style" );
				constructButtonCount += buttons.Count;
			}
			check.Equal( 2 + 4 * 3, constructButtonCount, "two construct header buttons and three per row" );
			var firstRow = Rows( sheet )[0].Descendants.OfType<UIButton>().ToList();
			check.True( firstRow.Count == 3 && firstRow[0].HasClass( "active" ) && !firstRow[1].HasClass( "active" ), "the source row's From button is active" );
			if ( firstRow.Count == 3 )
			{
				check.Equal( "#align.sheet.remove", firstRow[2].Tooltip, "remove has its phrase as tooltip" );
				check.Equal( "", firstRow[2].Text ?? "", "remove has no text" );
				check.Equal( "close", firstRow[2].Icon, "remove shows its icon" );
			}
			CheckOffsetButtons( check, sheet );

			var originalRow = Rows( sheet )[0];
			tool.SourceSlot = 2;
			tool.TargetSlot = 1;
			sheet.Tick();
			check.True( Rows( sheet )[1].HasClass( "source" ), "the chosen source is marked after a change" );
			check.True( Rows( sheet )[0].HasClass( "target" ), "the chosen target is marked after a change" );
			check.True( firstRow.Count == 3 && Rows( sheet )[0] == originalRow && !originalRow.HasClass( "source" ) &&
				!firstRow[0].HasClass( "active" ) && firstRow[1].HasClass( "active" ),
				"changing slots updates the same row and buttons in place" );

			set.RemoveAt( 3 );
			sheet.Tick();
			check.Equal( 3, Rows( sheet ).Count, "rows follow the list" );

			set.Clear();
			sheet.Tick();
			check.Equal( 0, Rows( sheet ).Count, "no rows when empty" );

			anchor = new GameObject( true, "align_test_moving_anchor" );
			tool.SourceSlot = 0;
			tool.TargetSlot = 0;
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, anchor, origin, Vector3.Zero ) );
			AlignTestScene.Add( set, AlignConstructKind.Point, Vector3.Up, Vector3.Zero );
			AlignTestScene.Add( set, AlignConstructKind.Point, Vector3.Right, Vector3.Zero );
			sheet.Tick();
			var anchored = Rows( sheet )[0];
			var version = set.Version;
			var before = AlignConstructCodec.Encode( set );
			anchor.WorldPosition += Vector3.Up * 16f;
			sheet.Tick();
			check.True( version == set.Version && before != AlignConstructCodec.Encode( set ) &&
				Rows( sheet )[0] == anchored && anchored.HasClass( "source" ), "moving anchor changes the world snapshot without rebuilding rows" );
			check.Near( origin + Vector3.Up * 16f, set.Items[0].WorldOrigin(), 0.001f, "moving point follows its anchor" );
			anchor.DestroyImmediate();
			sheet.Tick();
			check.True( version == set.Version && anchored.HasClass( "gone" ) && !anchored.HasClass( "source" ) &&
				Rows( sheet )[1].HasClass( "source" ) && Rows( sheet )[2].HasClass( "target" ),
				"automatic picks skip an anchor lost before host pruning" );
			tool.SourceSlot = 1;
			sheet.Tick();
			check.True( tool.SourceIndex() == -1 && !Rows( sheet ).Any( x => x.HasClass( "source" ) ),
				"an explicit dead slot never silently selects a survivor" );

			check.Equal( "#align.kind.plane", AlignConstructNames.Kind( AlignConstructKind.Plane ), "kind phrase" );
			check.Equal( "#align.pick.attachment", AlignConstructNames.Pick( AlignPickMode.Attachment ), "pick phrase" );
		}
		finally
		{
			sheet?.Delete( true );
			if ( anchor.IsValid() ) anchor.DestroyImmediate();
			holder.DestroyImmediate();
		}

		return check.Result();
	}

	/// <summary>
	/// The set holds point, point, line, plane (all at <paramref name="origin"/> except the second
	/// point) and one pending click; the first two are the source and target.
	/// </summary>
	static void CheckDrawing( AlignCheck check, AlignConstructSet set, Vector3 origin )
	{
		var lines = AlignConstructDraw.Segments( set, 0, 1 );

		// Point cross 3 + point cross 3 + line arrow 3 + plane square 4 and normal arrow 3 + pending cross 3.
		check.Equal( 19, lines.Count, "lines for every construct and the pending click" );
		if ( lines.Count != 19 ) return;

		check.True( lines.Take( 6 ).All( x => x.Color == AlignLook.Accent ), "source and target in the accent colour" );
		check.True( lines.Skip( 6 ).Take( 10 ).All( x => x.Color == AlignLook.Valid.WithAlpha( 0.7f ) ), "the rest in faded white" );
		check.True( lines.Skip( 16 ).All( x => x.Color == AlignLook.Accent.WithAlpha( 0.6f ) ), "pending clicks in faded accent" );

		// A point is three crossing lines centred on it, each twice the point size long.
		for ( int i = 0; i < 3; i++ )
		{
			check.Near( origin, (lines[i].From + lines[i].To) * 0.5f, 0.001f, "point cross centred" );
			check.Near( AlignConstructDraw.PointSize * 2, lines[i].From.Distance( lines[i].To ), 0.001f, "point cross size" );
		}

		// A line is an arrow along its direction, ending past the origin.
		check.Near( origin + Vector3.Up * AlignConstructDraw.LineLength, lines[6].To, 0.001f, "line arrow tip" );
		check.True( lines[6].From.z < origin.z, "line arrow starts behind the origin" );
		check.Near( lines[6].To, lines[7].From, 0.001f, "arrow head at the tip" );

		// A plane is a square around its origin, flat across its normal, with the normal as an arrow.
		for ( int i = 9; i < 13; i++ )
		{
			check.Near( origin.x, lines[i].From.x, 0.001f, "square lies across the normal" );
			check.Near( AlignConstructDraw.PlaneSize * MathF.Sqrt( 2f ), lines[i].From.Distance( origin ), 0.01f, "square corner distance" );
		}
		check.Near( lines[9].From, lines[12].To, 0.001f, "the square is closed" );
		check.Near( origin, lines[13].From, 0.001f, "normal arrow from the origin" );
		check.Near( origin + Vector3.Forward * AlignConstructDraw.PlaneSize, lines[13].To, 0.001f, "normal arrow along the normal" );

		check.Near( Vector3.Up, (lines[16].From + lines[16].To) * 0.5f, 0.001f, "pending click drawn where it was clicked" );
	}

	static void CheckOffsetButtons( AlignCheck check, AlignConstructSheet sheet )
	{
		var panels = sheet.Descendants.OfType<AlignOffsetPanel>().ToList();
		check.Equal( 1, panels.Count, "one offset editor" );
		if ( panels.Count != 1 ) return;

		var panel = panels[0];
		var buttons = panel.Descendants.OfType<UIButton>().ToList();
		check.Equal( 6, buttons.Count, "six offset buttons" );
		check.True( buttons.Any( button => button.HasClass( "grid-lock" ) ), "offset editor has Grid Lock" );
		check.True( buttons.Any( button => button.HasClass( "zero" ) ), "offset editor has reset" );

		var moveGroups = 0;
		var turnGroups = 0;
		foreach ( var section in panel.Descendants )
		{
			var move = section.HasClass( "move-grid" );
			if ( !move && !section.HasClass( "turn-grid" ) ) continue;
			if ( move ) moveGroups++;
			else turnGroups++;
			var stepButtons = section.Descendants.OfType<UIButton>().ToList();
			var grid = move ? "move grid" : "turn grid";
			check.Equal( 2, stepButtons.Count, grid + " has two step buttons" );
			check.True( stepButtons.Any( button => button.HasClass( "decrease" ) ), grid + " has a decrease button" );
			check.True( stepButtons.Any( button => button.HasClass( "increase" ) ), grid + " has an increase button" );
		}
		check.Equal( 1, moveGroups, "offset editor has one move grid step group" );
		check.Equal( 1, turnGroups, "offset editor has one turn grid step group" );
	}

	static List<Panel> Rows( Panel sheet ) => sheet.Descendants.Where( x => x.HasClass( "align-row" ) ).ToList();
}
