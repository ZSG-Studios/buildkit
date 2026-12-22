using Sandbox.UI;

/// <summary>Measure the mounted Player Filter in logical 217, 325 and 650 pixel panels.</summary>
public sealed class CircuitSpacingTests
{
	static readonly CircuitSpacingTests test = new();
	static readonly int[] widths = { 217, 325, 650 };
	GameObject holder;
	Panel body;
	CircuitPlayerPicker picker;
	int widthIndex, frames;
	float narrowHelpHeight;

	public static string Advance()
	{
		var result = "";
		try
		{
			result = test.Step();
			return result;
		}
		finally
		{
			if ( result != "WAIT" ) Cleanup();
		}
	}

	public static string Cleanup()
	{
		test.body?.Delete( true );
		if ( test.holder.IsValid() ) test.holder.DestroyImmediate();
		test.holder = null;
		test.body = null;
		test.picker = null;
		test.widthIndex = test.frames = 0;
		test.narrowHelpHeight = 0;
		return "";
	}

	string Step()
	{
		if ( !holder.IsValid() )
		{
			if ( !Game.IsPlaying || !Networking.IsHost || !Game.ActiveScene.IsValid() ) return "requires a disposable Play host";
			holder = new GameObject( false, "circuit_test_player_filter_spacing" );
			holder.NetworkMode = NetworkMode.Never;
			holder.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			var screen = holder.AddComponent<ScreenPanel>();
			holder.Enabled = true;
			body = screen.GetPanel().AddChild<Panel>();
			body.Style.FlexDirection = FlexDirection.Column;
			body.Style.Height = Length.Percent( 100 );
			body.Style.OverflowY = OverflowMode.Scroll;
			body.Style.Width = Length.Pixels( widths[0] );
			var place = new CircuitPlacer( true );
			place.Choose( "gate.player_filter" );
			var sheet = body.AddChild( new CircuitCatalogSheet( place, true ) );
			picker = sheet.Descendants.OfType<CircuitPlayerPicker>().FirstOrDefault();
			var search = picker?.Descendants.OfType<TextEntry>().FirstOrDefault();
			if ( search is null ) return "missing mounted Player Filter search";
			// A valid, exact offline search supplies a row without requiring another player.
			search.Text = "76561197960265729";
			return "WAIT";
		}

		if ( frames++ < 3 ) return "WAIT";
		var searchBox = picker.Descendants.OfType<TextEntry>().FirstOrDefault();
		var help = picker.Children.FirstOrDefault( panel => panel.HasClass( "part-note" ) || panel.HasClass( "filter-help" ) );
		var row = Find( picker, "filter-player" );
		var pick = Find( row, "filter-pick" );
		var actions = Find( row, "filter-actions" );
		var allow = Find( row, "filter-allow" );
		var block = Find( row, "filter-block" );
		if ( !HasBounds( body ) || !HasBounds( searchBox ) || !HasBounds( help ) ||
			!HasBounds( row ) || !HasBounds( pick ) || !HasBounds( actions ) || !HasBounds( allow ) || !HasBounds( block ) )
			return frames < 90 ? "WAIT" : $"missing rendered Filter bounds at {widths[widthIndex]} px";

		var width = widths[widthIndex];
		var scale = body.Box.Rect.Width / width;
		var searchGap = (help.Box.Rect.Top - searchBox.Box.Rect.Bottom) / scale;
		var rowGap = (row.Box.Rect.Top - help.Box.Rect.Bottom) / scale;
		var buttonGap = (block.Box.Rect.Left - allow.Box.Rect.Right) / scale;
		var actionGap = Gap( pick.Box.Rect, actions.Box.Rect ) / scale;
		var helpHeight = help.Box.Rect.Height / scale;
		Log.Info( $"[Circuit Filter spacing] width={width} searchGap={searchGap:0.0} helpGap={rowGap:0.0} buttonGap={buttonGap:0.0} actionGap={actionGap:0.0} helpHeight={helpHeight:0.0} allowPadding={allow.Box.Padding.Left:0.0}/{allow.Box.Padding.Top:0.0} blockPadding={block.Box.Padding.Left:0.0}/{block.Box.Padding.Top:0.0}" );

		if ( searchGap < 7.5f || rowGap < 7.5f || buttonGap < 1 || actionGap < 1 )
			return $"Filter help or buttons lack their spacing at {width} px";
		if ( Math.Abs( allow.Box.Rect.Center.y - block.Box.Rect.Center.y ) > scale )
			return $"Allow and Block are not paired on one line at {width} px";
		if ( widthIndex == 0 ? actions.Box.Rect.Top < pick.Box.Rect.Bottom :
			Math.Abs( actions.Box.Rect.Center.y - pick.Box.Rect.Center.y ) > scale )
			return $"Player identity and actions are on the wrong lines at {width} px";
		if ( !Inside( picker.Box.Rect, body.Box.Rect, scale ) || !Inside( help.Box.Rect, picker.Box.Rect, scale ) ||
			!Inside( row.Box.Rect, picker.Box.Rect, scale ) || !Inside( pick.Box.Rect, row.Box.Rect, scale ) ||
			!Inside( actions.Box.Rect, row.Box.Rect, scale ) || !Inside( allow.Box.Rect, actions.Box.Rect, scale ) ||
			!Inside( block.Box.Rect, actions.Box.Rect, scale ) )
			return $"Filter help or action bounds clip or overlap at {width} px";
		if ( !Padded( allow ) || !Padded( block ) )
			return $"Filter actions have no inner padding at {width} px";
		if ( widthIndex == 0 ) narrowHelpHeight = helpHeight;
		if ( widthIndex == widths.Length - 1 )
			return narrowHelpHeight > helpHeight + 1 ? "" : "narrow Filter help did not wrap relative to the wide layout";

		widthIndex++;
		frames = 0;
		body.Style.Width = Length.Pixels( widths[widthIndex] );
		return "WAIT";
	}

	static Panel Find( Panel parent, string name ) => parent?.Descendants.FirstOrDefault( child => child.HasClass( name ) );
	static bool HasBounds( Panel panel ) => panel.IsValid() && panel.IsVisible && panel.Box.Rect.Width > 0 && panel.Box.Rect.Height > 0;
	static bool Padded( Panel panel ) => panel.Box.Padding.Left > 0 && panel.Box.Padding.Right > 0 &&
		panel.Box.Padding.Top > 0 && panel.Box.Padding.Bottom > 0;
	static bool Inside( Rect inner, Rect outer, float tolerance ) => inner.Left >= outer.Left - tolerance &&
		inner.Right <= outer.Right + tolerance && inner.Top >= outer.Top - tolerance && inner.Bottom <= outer.Bottom + tolerance;

	static float Gap( Rect a, Rect b ) => Math.Max(
		Math.Max( b.Left - a.Right, a.Left - b.Right ),
		Math.Max( b.Top - a.Bottom, a.Top - b.Bottom ) );
}
