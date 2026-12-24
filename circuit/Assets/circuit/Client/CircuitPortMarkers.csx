using Sandbox.UI;

/// <summary>One tool-local readout with no cursor, focus, collision or replicated objects.</summary>
public sealed class CircuitPortMarkers
{
	// More layout pixels inside the same world-space pick rectangle.
	public const float Density = 2f;
	public static readonly Color Glow = "#7ce38b";
	public static readonly Color Dimmed = Color.White.WithAlpha( 0.35f );

	// A port name longer than this scrolls at the label screens' speed instead of shrinking or wrapping.
	public const int NameWindow = 14;
	public static string NameAt( string id, float time ) =>
		id.Length <= NameWindow ? id : CircuitLabelScreens.Ticker( id, NameWindow, time );
	private readonly List<Label> nameLabels = new();

	GameObject surface;
	Sandbox.WorldPanel panel;
	Panel body;
	CircuitPortMarker first;
	int columnCount;
	int rowCount;
	readonly List<Panel> cards = new();
	readonly List<Panel> signals = new();

	public void Hide()
	{
		// Disabling a WorldPanel releases its panel tree. Retire the cached cards with it.
		if ( surface is not null ) Close();
	}

	public void Close()
	{
		if ( surface.IsValid() )
		{
			surface.Enabled = false;
			surface.Destroy();
		}
		surface = null;
		panel = null;
		body = null;
		first = null;
		cards.Clear();
		signals.Clear();
		nameLabels.Clear();
	}

	void Open()
	{
		surface = new GameObject( false, "circuit_port_cards" );
		surface.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		surface.NetworkMode = NetworkMode.Never;
		surface.Tags.Add( "circuit_monitor_surface" );
		panel = surface.AddComponent<Sandbox.WorldPanel>();
		// Draw the aimed cards above world geometry without changing their pick plane.
		panel.RenderOptions.Game = false;
		panel.RenderOptions.Overlay = true;
		panel.LookAtCamera = false;
		// WorldPanel renders two physical pixels per layout pixel.
		panel.RenderScale = 0.5f;
		panel.InteractionRange = 0f;
		surface.Enabled = true;
		body = panel.GetPanel().AddChild<Panel>( "wire-float" );
		body.StyleSheet.Load( "/circuit/Client/CircuitToolSheets.scss" );
		body.StyleSheet.Load( "/circuit/Client/CircuitMotionCards.scss" );
	}

	void Build( IReadOnlyList<CircuitPortMarker> markers, CircuitPortCardLayout layout )
	{
		body.DeleteChildren( true );
		body.SetClass( "wire-motion", layout.Motion );
		cards.Clear();
		signals.Clear();
		nameLabels.Clear();
		panel.PanelSize = new Vector2( layout.Columns * CircuitPortCardLayout.CellWidth * Density, layout.Rows * CircuitPortCardLayout.CellHeight * Density );
		var columns = new List<Panel>();
		for ( var i = 0; i < layout.Columns; i++ )
			columns.Add( body.AddChild<Panel>( "wire-column" ) );
		for ( var i = 0; i < markers.Count; i++ )
		{
			var marker = markers[i];
			var input = marker.Port.IsInput;
			var column = layout.ColumnOf( marker );
			if ( layout.Motion && marker.Heading is not null )
			{
				var title = columns[column].AddChild<Label>( "wire-motion-group" );
				title.Style.Height = Length.Percent( 100f / layout.Rows );
				title.Text = marker.Heading;
			}
			var cell = columns[column].AddChild<Panel>( "wire-cell" );
			cell.Style.Height = Length.Percent( 100f / layout.Rows );
			var card = cell.AddChild<Panel>( "wire-card" );
			cards.Add( card );
			signals.Add( card.AddChild<Panel>( "wire-signal" ) );
			CircuitSheetPhrase.Set( card.AddChild<Label>( "wire-direction" ), input ? "#circuit.wire.in" : "#circuit.wire.out" );
			var name = card.AddChild<Label>( "wire-port-id" );
			name.Tokenize = false;
			name.Style.WhiteSpace = marker.Port.Id.Length > NameWindow ? WhiteSpace.NoWrap : WhiteSpace.Normal;
			name.Style.WordBreak = WordBreak.BreakAll;
			name.Style.TextOverflow = TextOverflow.None;
			name.Text = NameAt( marker.Port.Id, Time.Now );
			nameLabels.Add( name );
			name.Style.FontSize = Length.Pixels( marker.Port.Id.Length > 12 ? 18 : 21 );
			card.AddChild<IconPanel>( "wire-linked" ).Text = "link";
		}
		first = markers[0];
		columnCount = layout.Columns;
		rowCount = layout.Rows;
	}

	public void Draw( IReadOnlyList<CircuitPortMarker> markers, bool names, CircuitPort hovered, CircuitPortCardLayout layout )
	{
		if ( markers.Count == 0 || layout.Rows == 0 || !CircuitView.Near( layout.Centre ) )
		{
			Hide();
			return;
		}
		if ( !surface.IsValid() || !surface.Enabled || !panel.IsValid() )
		{
			Close();
			Open();
		}
		surface.WorldTransform = new Transform( layout.Centre, Rotation.LookAt( -layout.View.Forward, layout.View.Up ), layout.Unit * (20f / Density) );
		if ( first != markers[0] || cards.Count != markers.Count || columnCount != layout.Columns || rowCount != layout.Rows ) Build( markers, layout );
		body.SetClass( "compact", !names );
		for ( var i = 0; i < markers.Count; i++ )
		{
			var marker = markers[i];
			var card = cards[i];
			card.SetClass( "hot", marker.Port == hovered );
			card.SetClass( "linked", marker.Wired );
			card.SetClass( "incompatible", marker.Colour == Dimmed );
			card.SetClass( "compatible", marker.Colour == Glow );
			signals[i].Style.BackgroundColor = marker.Colour;
			nameLabels[i].Text = NameAt( marker.Port.Id, Time.Now );
		}
	}
}
