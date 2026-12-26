using System.Text.Json.Nodes;
using Sandbox.UI;

/// <summary>
/// The searchable component list in the Circuit Component and Gate tools' settings sheet: a search
/// box, then the entries grouped by category. Clicking an entry chooses it; the chosen entry shows
/// the accent border and a check (selection never changes a row's size). It reads the shared
/// <see cref="CircuitPlacer"/> each tool owns, so both tools show exactly their own offer.
/// </summary>
public sealed class CircuitCatalogSheet : CircuitClickPanel
{
	readonly CircuitPlacer place;
	readonly TextEntry search;
	readonly Panel tv;
	readonly Panel settings;
	readonly bool single;
	readonly bool live;
	// The placed part whose live settings these are, if any.
	readonly CircuitComponent target;
	string wiredShown, endsShown, paintsShown;
	readonly List<Color> inks = new();
	string readingShown;
	readonly List<CircuitPort> wired = new();
	Panel wiredRows;
	readonly List<Label> wiredValues = new();
	bool editingShown;

	public static bool Configurable( CircuitComponent part )
	{
		if ( !part.IsValid() || !part.Active || part.GameObject.IsDestroyed || !CircuitCatalog.Allowed( part ) ) return false;
		var entry = CircuitCatalog.Find( part.CatalogId );
		return part is CircuitDoorDevice || entry is not null;
	}

	// Fixed gates, fitted hardware and chips can be named without invoking a settings factory.
	public static bool HasLiveFields( CircuitPlacer draft )
	{
		if ( draft.Entry == "control.door" ) return true;
		var entry = CircuitCatalog.Find( draft.Entry );
		return entry is not null && entry.Id != "control.fading_door";
	}

	// A separate draft prevents live edits from changing the placement tool's preferences.
	public static CircuitPlacer LiveDraft( CircuitComponent part )
	{
		if ( !Configurable( part ) ) return null;
		var entry = CircuitCatalog.Find( part.CatalogId );
		var draft = new CircuitPlacer( entry?.IsGate == true ) { Entry = part.CatalogId };
		// The tag row shows the accent of the part's own district until one is picked.
		draft.District = part is CircuitDoorDevice door ? door.District : CircuitDistrict.Read( part.GameObject );
		if ( !HasLiveFields( draft ) ) return draft;
		// A part with nothing but its tag colour carries only that: a chip's source stays out of the draft.
		if ( part.CatalogId != "gate.player_filter" && CircuitPartSettings.For( draft ) is null )
		{
			var only = new JsonObject();
			only["TagColor"] = Json.ToNode( part.TagColor );
			draft.Settings = only.ToJsonString();
		}
		else draft.Settings = part.Serialize().ToJsonString();
		return draft;
	}
	TextEntry size;
	SliderControl slider;
	float displayed;
	float position;
	readonly Panel list;
	string shownSearch;
	string shownEntry;
	int catalogRevision;

	// Built-ins use resource keys. Registered components supply validated English captions.
	public static void Caption( Label label, string text )
	{
		if ( text.StartsWith( "#circuit.", StringComparison.Ordinal ) ) CircuitSheetPhrase.Set( label, text );
		else label.Text = text;
	}
	readonly CircuitConnectionList connections;
	readonly List<CircuitWireEnd> ends = new();
	CircuitComponent observed;
	string previousEnds;
	string previousEntry;
	string previousSettings;
	bool previousEditing;
	int previousSlots;
	int previousForgettable;
	int previewSlots;
	string previousPorts;
	string previousLoss;
	bool previousRemoves;
	readonly CircuitEditPreview preview = new();
	double refreshAt;

	public static bool FadingQuery( string value )
	{
		var term = (value ?? "").Trim().Replace( "_", " " );
		return term.StartsWith( "fad", StringComparison.OrdinalIgnoreCase ) &&
			CircuitCatalog.Find( "control.fading_door" )?.Matches( term ) == true;
	}

	public static string MotionHint( string value )
	{
		var term = (value ?? "").Trim().ToLowerInvariant();
		if ( term == "gps" || term == "position" || term == "location" ) return "#circuit.discover.position";
		if ( term == "rotation" || term == "gyroscope" || term == "angle" ) return "#circuit.discover.rotation";
		if ( term == "speedometer" || term == "speed" || term == "velocity" ) return "#circuit.discover.movement";
		return null;
	}

	public static void SelectFade()
	{
		var player = Player.FindLocalPlayer();
		var inventory = player.IsValid() ? player.GetComponent<PlayerInventory>() : null;
		if ( !inventory.IsValid() ) return;
		inventory.SetToolMode( "circuit_door" );
		var gun = inventory.GetWeapon<Toolgun>();
		var door = gun.IsValid() ? gun.GetMode<CircuitDoorTool>() : null;
		if ( door.IsValid() ) door.Fading = true;
	}

	/// <summary>
	/// Makes the sheet for the placer <paramref name="place"/> belongs to.
	/// </summary>
	public CircuitCatalogSheet( CircuitPlacer place, bool single = false, bool live = false, CircuitComponent target = null )
	{
		this.place = place;
		this.target = target;
		this.single = single || live;
		this.live = live;
		AddClass( "circuit-catalog" );
		// The guest can mount an older catalog stylesheet. Keep the working controls
		// legible with Sandbox theme values, then let the full sheet supply its styling.
		StyleSheet.Parse( @"
			@import ""/UI/Theme.scss"";

			@mixin component-theme
			{
				.circuit-catalog {
					gap: 8px;
					font-size: $ui-settings-font;
					color: $ui-text;
					.circuit-tv {
						display: none;
						&.active { display: flex; }
						align-items: center;
						flex-shrink: 0;
						width: 100%;
						gap: 8px;
						.tv-caption { max-width: 40%; white-space: normal; flex-shrink: 0; }
						.tv-slider {
							min-width: 0;
							flex-grow: 1;
							flex-basis: 0;
							height: $ui-menu-control-height;
							pointer-events: all;
						}
						.tv-size {
							@include ui-text-entry;
							width: 22%;
							flex-shrink: 0;
							height: $ui-menu-control-height;
							text-align: center;
							pointer-events: all;
						}
					}
					.filter-picker, .filter-rows {
						flex-direction: column;
						width: 100%;
						min-width: 0;
						flex-shrink: 0;
						gap: 8px;
					}
					.filter-picker {
						padding-bottom: 8px;
						.circuit-search { width: 100%; min-height: $ui-menu-control-height; flex-shrink: 0; }
						.mode-choices { align-items: center; }
						.part-note { padding: 2px 0; }
					}
					.filter-player {
						width: 100%;
						min-width: 0;
						flex-wrap: wrap;
						align-items: center;
						background-color: $ui-well;
						border-radius: $ui-menu-radius;
						gap: 8px;
						padding: 8px;
						flex-shrink: 0;
						.filter-pick {
							min-width: 116px; flex-shrink: 0;
							flex-grow: 1;
							align-items: center;
							gap: 8px;
							pointer-events: all;
							cursor: pointer;
							&:hover { background-color: $ui-hover-fill; }
						}
						.filter-avatar { width: $ui-menu-control-height; height: $ui-menu-control-height; flex-shrink: 0; border-radius: $hud-radius-sm; }
						.filter-name { min-width: 0; flex-shrink: 1; color: $ui-text; white-space: nowrap; text-overflow: ellipsis; overflow: hidden; }
						.filter-actions {
							flex-shrink: 0;
							max-width: 100%;
							flex-wrap: wrap;
							gap: 8px;
						}
						.filter-action {
							min-width: 64px;
							min-height: $ui-menu-control-height;
							text-align: center;
							padding: 6px 8px;
							flex-shrink: 0;
							background-color: $ui-control-bg;
							border-radius: $ui-menu-radius;
							color: $ui-text;
							pointer-events: all;
							cursor: pointer;
							&:hover { background-color: $ui-hover-fill; }
							&.selected { @include ui-selected( $ui-catalog-selected-bg ); }
						}
					}
					.circuit-part-settings {
						flex-direction: column;
						flex-shrink: 0;
						width: 100%;
						gap: 8px;
						.part-fields { width: 100%; min-width: 0; flex-shrink: 0; .sheet-row { padding: 6px 0; > .label { white-space: normal; } } }
						.part-note { width: 100%; min-width: 0; flex-shrink: 0; white-space: normal; color: $ui-text; }
						.part-wired-rows { width: 100%; flex-shrink: 0; flex-direction: column; }
						.part-wired {
							width: 100%;
							flex-shrink: 0;
							align-items: center;
							gap: 8px;
							min-height: $ui-menu-control-height; padding: 6px 8px;
							color: $ui-text-label;
							.wired-name { flex-grow: 1; min-width: 0; }
							.wired-value { color: $ui-text-strong; white-space: nowrap; }
							.wire-dots { flex-shrink: 0; flex-wrap: wrap; align-items: center; gap: 3px; }
							.wire-dot { width: 10px; height: 10px; flex-shrink: 0; border-radius: 5px; }
						}
						.part-reset {
							width: 100%;
							align-items: center;
							flex-shrink: 0;
							gap: 8px;
							min-height: $ui-menu-control-height; padding: 6px 8px;
							color: $ui-text-strong;
							background-color: $ui-well;
							border-radius: $ui-menu-radius;
							pointer-events: all;
							cursor: pointer;
							&:hover { background-color: $ui-hover-fill; }
							> label { min-width: 0; white-space: normal; }
						}
					}
					.mode-choices {
						width: 100%;
						flex-wrap: wrap;
						flex-shrink: 0;
						gap: 8px;
						.mode-option {
							max-width: 100%;
							flex-shrink: 0;
							white-space: normal;
							min-height: $ui-menu-control-height; padding: 6px 9px;
							border-radius: $ui-menu-radius;
							background-color: $ui-well;
							color: $ui-text;
							pointer-events: all;
							cursor: pointer;
							&:hover { background-color: $ui-hover-fill; }
							&.selected { @include ui-selected( $ui-catalog-selected-bg ); }
						}
					}
				}
			}

			@import ""/UI/Theme/Apply.scss"";
		", true );
		StyleSheet.Load( "/circuit/Client/CircuitCatalogSheet.scss" );
		// The stock guest may build the native sheet before addon styles are available.
		Style.FlexDirection = FlexDirection.Column;
		Style.Width = Length.Percent( 100 );
		Style.FlexShrink = 0;

		if ( !this.single )
		{
			search = AddChild<TextEntry>( "circuit-search" );
			search.Placeholder = "#circuit.sheet.search";
		}
		tv = AddChild<Panel>( "circuit-tv" );
		connections = new CircuitConnectionList();
		connections.AddClass( "connected-ports" );
		AddChild( connections );
		settings = AddChild<Panel>( "circuit-part-settings" );
		if ( !this.single ) list = AddChild<Panel>( "circuit-list" );
		Rebuild();
	}

	/// <summary>
	/// Rebuilds the rows when the search text or the chosen entry changed.
	/// </summary>
	public override void Tick()
	{
		base.Tick();

		if ( editingShown != place.Editing || (target.IsValid() && (wiredShown != target.WiredInputs || endsShown != target.WireEnds || paintsShown != target.WirePaints)) ) { Keep(); BuildSettings(); }
		if ( wired.Count > 0 && target.IsValid() && readingShown != target.Readout ) ShowWired();
		Restore();
		if ( search?.Text != shownSearch || place.Entry != shownEntry || catalogRevision != CircuitExtensions.Revision() ) Rebuild();
		// A receipt can arrive, expire or be consumed between aim samples.
		if ( !live && IsVisible && (Time.NowDouble >= refreshAt || previousLoss != Receipt( observed )) )
		{
			refreshAt = Time.NowDouble + 0.12;
			RefreshConnections();
		}
		ResolveFieldNames();
		if ( list is not null ) RevealSelected();
		if ( slider is null ) return;
		if ( place.TvScale != displayed ) RefreshSize();
		else if ( slider.Value != position )
		{
			place.TvScale = (float)Math.Round( (double)slider.Value * 20 ) / 20f;
			RefreshSize();
		}
	}

	// Something in the stock menu can leave a newly shown list scrolled far past the chosen row, so hold it
	// on that row for the first half second. A gap between ticks means the menu was closed.
	void RevealSelected()
	{
		var now = Time.NowDouble;
		if ( !IsVisible || now - listTickedAt > 0.2 ) listShownAt = now;
		listTickedAt = now;
		if ( !IsVisible || now - listShownAt > 0.5 || list.ComputedStyle is null ) return;
		var chosen = list.Children.FirstOrDefault( x => x.HasClass( "selected" ) );
		list.ScrollTo( Vector2.Zero );
		if ( chosen is not null ) list.ScrollIntoView( chosen.Box.Rect );
	}

	// A rebuilt settings block is empty for a frame, which would pull the menu back up. Hold its place.
	readonly Dictionary<Panel, Vector2> kept = new();
	int keepTicks;

	void Keep()
	{
		if ( keepTicks > 0 ) return;
		kept.Clear();
		for ( var panel = Parent; panel is not null; panel = panel.Parent )
			if ( panel.ScrollOffset.y > 0 ) kept[panel] = panel.ScrollOffset;
		keepTicks = 4;
	}

	void Restore()
	{
		if ( keepTicks <= 0 ) return;
		keepTicks--;
		foreach ( var pair in kept )
			if ( pair.Key.IsValid() ) pair.Key.ScrollOffset = pair.Value;
	}

	double listShownAt;
	double listTickedAt;

	// The selected device owns the ports. Never depend on which properties are expanded.
	void RefreshConnections()
	{
		var player = Player.FindLocalPlayer();
		var inventory = player.IsValid() ? player.GetComponent<PlayerInventory>() : null;
		var gun = inventory.IsValid() ? inventory.GetWeapon<Toolgun>() : null;
		var tool = gun.IsValid() ? gun.GetCurrentMode() : null;
		CircuitComponent target = null;
		if ( (tool is CircuitSpawnTool spawn && spawn.Place == place) ||
			(tool is CircuitGateTool gate && gate.Place == place) ||
			(tool is CircuitDoorTool door && door.Fading && door.Fade == place) )
		{
			var hit = place.Placement( tool );
			if ( hit.IsValid() && !hit.IsPlayer ) target = hit.GameObject.GetComponentInParent<CircuitComponent>();
		}
		ShowConnections( target );
	}

	// The private preview describes layout only. Never arm it or estimate losses from WireEnds.
	string Receipt( CircuitComponent target )
	{
		var active = place.Preview;
		if ( !place.Editing || !target.IsValid() || !active.Waiting ||
			!active.Matches( target, place.Entry, place.Settings, place.TvScale ) ) return null;
		return active.LossRows;
	}

	public void ShowConnections( CircuitComponent target )
	{
		var text = target.IsValid() ? target.WireEnds : null;
		var slots = target.IsValid() && target is CircuitMultiGate active ? active.Slots : 0;
		// Native links can change without changing either Slots or WireEnds.
		var forgettable = place.GatesOnly && target.IsValid() && target is CircuitMultiGate gate ? gate.ForgettableMask() : 0;
		if ( previewSlots != slots ) { preview.Clear(); previewSlots = slots; }
		var editing = place.Editing && preview.Update( target, place.Entry, place.Settings, place.TvScale );
		if ( !editing ) preview.Clear();
		var removes = editing && preview.Removes;
		var loss = removes ? Receipt( target ) : null;
		if ( previousLoss == loss && previousRemoves == removes && observed == target && previousEnds == text && previousEntry == place.Entry && previousSettings == place.Settings &&
			previousEditing == editing && previousSlots == slots && previousForgettable == forgettable && previousPorts == preview.Ports ) return;
		var reset = observed != target || previousLoss != loss || previousRemoves != removes;
		previousLoss = loss;
		previousRemoves = removes;
		previousEditing = editing;
		previousSettings = place.Settings;
		previousSlots = slots;
		previousForgettable = forgettable;
		previousPorts = preview.Ports;
		observed = target;
		previousEnds = text;
		previousEntry = place.Entry;
		connections.ResetRows( reset );
		connections.SetClass( "motion-preview", editing && preview.MotionOutputs is not null );
		if ( editing )
		{
			if ( removes ) ShowLoss( loss );
			CircuitSheetPhrase.Set( connections.Line( "circuit-category" ), "#circuit.edit.ports" );
			if ( preview.MotionOutputs is { } motion ) ShowMotion( motion );
			else connections.Line( "port-link" ).Text = preview.Ports;
		}
		if ( forgettable != 0 && target is CircuitMultiGate multi )
		{
			for ( int i = 2; i < CircuitMultiGate.Names.Length; i++ )
				if ( (forgettable & (1 << i)) != 0 ) AddRemoval( multi, CircuitMultiGate.Names[i] );
		}
		if ( removes || string.IsNullOrWhiteSpace( text ) ) return;
		var title = connections.Line( "circuit-category" );
		CircuitSheetPhrase.Set( title, "#circuit.discover.connected" );
		AddEnds( text, true );
		AddEnds( text, false );
	}

	void ShowMotion( IReadOnlyList<CircuitPort> outputs )
	{
		Label line = null;
		foreach ( var port in CircuitMotionGroups.Ordered( outputs ) )
		{
			var title = CircuitMotionGroups.Heading( port.Id );
			if ( title is not null )
			{
				var heading = connections.Line( "circuit-category" );
				heading.AddClass( "motion-group" );
				CircuitSheetPhrase.Set( heading, title );
				line = null;
			}
			if ( line is null )
			{
				line = connections.Line( "port-link" );
				line.AddClass( "motion-outputs" );
			}
			else line.Text += ", ";
			line.Text += port.Id + " · " + port.Type;
		}
	}

	void ShowLoss( string loss )
	{
		var kind = CircuitEditPreview.PairKind( loss );
		if ( kind > 0 )
		{
			var pair = connections.Line( "loss-note" );
			pair.AddClass( "loss-pair" );
			CircuitSheetPhrase.Set( pair, "#circuit.edit.pair" );
			if ( kind == 2 )
			{
				var weld = connections.Line( "loss-note" );
				weld.AddClass( "loss-weld" );
				CircuitSheetPhrase.Set( weld, "#circuit.edit.weld" );
			}
		}
		loss = CircuitEditPreview.WireRows( loss );
		if ( string.IsNullOrEmpty( loss ) )
		{
			var hint = connections.Line( "loss-note" );
			hint.AddClass( loss is null ? "loss-pending" : "loss-empty" );
			CircuitSheetPhrase.Set( hint, loss is null ? "#circuit.edit.review" : kind > 0 ? "#circuit.edit.no_wires" : "#circuit.edit.none" );
			return;
		}

		CircuitSheetPhrase.Set( connections.Line( "circuit-category" ), "#circuit.edit.lost" );
		if ( loss.Contains( "*" ) )
			CircuitSheetPhrase.Set( connections.Line( "loss-note" ), "#circuit.edit.native" );
		// Resolve short IDs across the whole receipt so shared prefixes stay distinct.
		var lines = loss.Split( '\n' );
		var labels = CircuitLossLabels.Format( loss );
		var complete = labels is not null && labels.Count == lines.Length;
		for ( int i = 0; i < lines.Length; i++ )
		{
			var row = connections.Line( "port-link" );
			row.AddClass( "loss-row" );
			row.Style.WhiteSpace = WhiteSpace.PreLine;
			row.Style.PointerEvents = PointerEvents.All;
			var original = lines[i];
			row.UserData = original;
			row.Tooltip = original;
			row.Text = complete && !string.IsNullOrWhiteSpace( labels[i] ) ? labels[i] : original;
		}
	}

	void AddRemoval( CircuitMultiGate gate, string id )
	{
		var button = connections.Content().AddChild<Panel>( "part-forget" );
		CircuitSheetPhrase.Set( button.AddChild<Label>(), "#circuit.edit.forget" );
		button.AddChild<Label>().Text = id;
		On( button, new CircuitClick { Act = "forget", Stop = true, Gate = gate, Name = id } );
	}

	void Forget( CircuitMultiGate gate, string id )
	{
		if ( !gate.IsValid() || !gate.CanForget( id ) ) return;
		var player = Player.FindLocalPlayer();
		var inventory = player.IsValid() ? player.GetComponent<PlayerInventory>() : null;
		var gun = inventory.IsValid() ? inventory.GetWeapon<Toolgun>() : null;
		if ( gun.IsValid() && gun.GetCurrentMode() is CircuitGateTool tool && tool.Place == place )
			tool.RemoveDisconnected( gate, id );
	}

	protected override void Run( CircuitClick click )
	{
		if ( click.Act == "forget" ) Forget( click.Gate, click.Name );
		else if ( click.Act == "size-submit" ) { CommitSize(); size.Blur(); }
		else if ( click.Act == "size-blur" ) CommitSize();
		else if ( click.Act == "size-escape" ) { size.Text = place.TvScale.ToString(); size.Blur(); }
		else if ( click.Act == "link" ) { Keep(); place.Editing = false; place.Linking = !place.Linking; BuildSettings(); }
		else if ( click.Act == "mode" ) place.Choose( click.Name );
		else if ( click.Act == "edit" ) { Keep(); place.Linking = false; place.Editing = !place.Editing; BuildSettings(); }
		else if ( click.Act == "reset" ) { Keep(); place.ResetSettings(); BuildSettings(); }
		else if ( click.Act == "fade" ) SelectFade();
		else if ( click.Act == "row" )
		{
			if ( CircuitCatalog.Find( click.Entry.Id ) == click.Entry ) place.Choose( click.Entry.Id );
		}
	}

	void AddEnds( string text, bool inputs )
	{
		CircuitWireEnds.Parse( text, inputs, ends );
		foreach ( var end in ends )
		{
			var name = end.OtherId;
			if ( Guid.TryParse( name, out var id ) )
			{
				var other = CircuitWireRegistry.Find( id );
				if ( other.IsValid() ) name = CircuitNames.Of( other ) + " [" + id.ToString( "N" ).Substring( 0, 8 ) + "]";
			}
			var row = connections.Line( "port-link" );
			row.Text = end.Port + (inputs ? " ← " : " → ") + name + " / " + end.OtherPort;
		}
	}

	void BuildSize()
	{
		bool show = !live && !place.GatesOnly && place.Chosen is not null && CircuitTvSize.Screen( place.Entry );
		tv.SetClass( "active", show );
		if ( !show )
		{
			tv.DeleteChildren( true );
			slider = null;
			size = null;
			return;
		}

		if ( slider is not null ) { RefreshSize(); return; }
		CircuitSheetPhrase.Set( tv.AddChild<Label>( "tv-caption" ), "#circuit.setting.tv_scale" );
		slider = tv.AddChild<SliderControl>( "tv-slider" );
		slider.ShowTextEntry = false;
		slider.ShowRange = false;
		slider.Min = 0.5f;
		slider.Max = 2f;
		slider.Step = 0.05f;
		slider.TickStep = 0.5f;
		size = tv.AddChild<TextEntry>( "tv-size" );
		On( size, new CircuitClick { Act = "size-submit", Event = "onsubmit" } );
		On( size, new CircuitClick { Act = "size-blur", Event = "onblur" } );
		On( size, new CircuitClick { Act = "size-escape", Event = "onescape" } );
		RefreshSize();
	}

	void CommitSize()
	{
		if ( size is null || !CircuitTvSize.Screen( place.Entry ) ) return;
		if ( float.TryParse( size.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.CurrentCulture, out var value ) )
			place.TvScale = value;
		RefreshSize();
		size.Text = displayed.ToString();
	}

	void RefreshSize()
	{
		displayed = place.TvScale;
		slider.Value = displayed;
		// Remember native slider rounding without quantizing a precise typed value.
		position = slider.Value;
		if ( !size.HasFocus ) size.Text = displayed.ToString();
	}

	// UISheet builds property names during its own Tick. Inspect only direct row captions,
	// once after construction. Values, user text and selected options stay with their controls.
	UISheet pendingFields;
	UISheet pendingTag;

	int captionTicks;

	void ResolveFieldNames()
	{
		// The tag row is its own sheet, so it needs its caption too.
		if ( pendingTag is not null )
		{
			var tagRows = pendingTag.Descendants.Where( x => x.HasClass( "sheet-row" ) ).ToList();
			foreach ( var label in tagRows.SelectMany( x => x.Children.OfType<Label>() ) )
				if ( label.HasClass( "label" ) ) CircuitSheetPhrase.Set( label, "#circuit.setting.tag_color" );
			if ( tagRows.Count > 0 ) pendingTag = null;
		}
		if ( pendingFields is null ) return;
		var rows = pendingFields.Descendants.Where( x => x.HasClass( "sheet-row" ) ).ToList();
		if ( rows.Count == 0 && ++captionTicks < 3 ) return;
		pendingFields = null;
		var titles = WiredTitles();
		foreach ( var row in rows )
		{
			foreach ( var label in row.Children.OfType<Label>().ToList() )
			{
				if ( !label.HasClass( "label" ) || string.IsNullOrEmpty( label.Text ) ) continue;
				label.Style.WhiteSpace = WhiteSpace.Normal;
				var text = label.Text;
				var id = text.StartsWith( "#" ) ? text.Substring( 1 ) : text;
				if ( titles.TryGetValue( text, out var port ) )
				{
					AddWired( port );
					row.Style.Display = DisplayMode.None;
				}
				if ( id.StartsWith( "circuit.setting.", StringComparison.Ordinal ) || id.StartsWith( "circuit.filter.", StringComparison.Ordinal ) )
					CircuitSheetPhrase.Set( label, "#" + id );
				if ( label is UIHintLabel caption && string.IsNullOrEmpty( caption.Hint ) )
					caption.Hint = CircuitSheetPhrase.FieldHint( label.Text );
			}
			Choices( row );
		}
		if ( wired.Count > 0 ) ShowWired();
	}

	// The engine builds a choice's buttons from the titles on the enum, which are phrase keys.
	static void Choices( Panel row )
	{
		foreach ( var button in row.Descendants.OfType<Button>().ToList() )
			if ( Choice( button.Text ) is { } text ) button.Text = text;
	}

	static string Choice( string title )
	{
		var id = title?.TrimStart( '#' );
		if ( id is null || !id.StartsWith( "circuit.choice.", StringComparison.Ordinal ) ) return null;
		var text = CircuitSheetPhrase.Resolve( "#" + id );
		return string.IsNullOrEmpty( text ) || text.TrimStart( '#' ) == id ? null : text;
	}

	// The setting titles that can name an input.
	static List<string> SettingKeys( string port )
	{
		// A list, as the script engine refuses "yield return".
		var keys = new List<string> { string.Concat( port.Select( ( c, i ) => i > 0 && char.IsUpper( c ) ? "_" + char.ToLowerInvariant( c ) : char.ToLowerInvariant( c ).ToString() ) ) };
		if ( port == "Min" ) keys.Add( "minimum" );
		if ( port == "Max" ) keys.Add( "maximum" );
		if ( port == "Speed" ) keys.Add( "move_speed" );
		if ( port == "Torque" ) keys.Add( "wheel_torque" );
		if ( port == "Limit" ) keys.Add( "pickup_limit" );
		return keys;
	}

	// The titles of the settings whose wired input wins over them. A row's label holds the translated title,
	// and scripts can't read a setting's property name, so the title is what ties a row to its input.
	Dictionary<string, CircuitPort> WiredTitles()
	{
		var titles = new Dictionary<string, CircuitPort>();
		if ( !target.IsValid() || wiredRows is null ) return titles;
		foreach ( var port in target.Ports.Inputs )
		{
			// If, Select and the typed gate inputs are values that a wire also wins over.
			var typed = target is CircuitIfGate || target is CircuitSelectGate || CircuitTypedInput.Owns( target, port.Id + "Value" );
			if ( !target.IsWired( port.Id ) || (!port.IsSetting && !typed) ) continue;
			foreach ( var key in SettingKeys( port.Id ) )
			{
				// Translated by a label, as the sheet's own rows are.
				var label = new Label { Text = "#circuit.setting." + key };
				titles[label.Text] = port;
				label.Delete( true );
			}
		}
		return titles;
	}

	// A setting whose input is wired is not the player's to change here: show what the wire sets.
	void AddWired( CircuitPort port )
	{
		var row = wiredRows.AddChild<Panel>( "part-wired" );
		row.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.wire.wired_setting" );
		row.AddChild<IconPanel>().Text = "cable";
		CircuitWireToolSheet.PortDots( row, target, port, inks );
		row.AddChild<Label>( "wired-name" ).Text = port.Id;
		wired.Add( port );
		wiredValues.Add( row.AddChild<Label>( "wired-value" ) );
	}

	// Host readings arrive as new text; a value that didn't change is left alone.
	void ShowWired()
	{
		readingShown = target.Readout;
		for ( var i = 0; i < wired.Count; i++ )
		{
			var value = string.IsNullOrEmpty( readingShown )
				? null
				: CircuitWireToolSheet.ValueFor( readingShown, wired[i], target.Ports );
			wiredValues[i].Tokenize = false;
			wiredValues[i].Text = value ?? "—";
		}
	}

	void BuildSettings()
	{
		wired.Clear();
		wiredValues.Clear();
		wiredShown = target.IsValid() ? target.WiredInputs : null;
		endsShown = target.IsValid() ? target.WireEnds : null;
		paintsShown = target.IsValid() ? target.WirePaints : null;
		pendingFields = null;
		pendingTag = null;
		settings.DeleteChildren( true );
		editingShown = place.Editing;
		if ( CircuitCatalog.IsExcluded( place.Entry ) ) return;
		if ( place.Entry == "control.door" )
		{
			AddTag();
			return;
		}
		if ( !live && (place.Entry == "physics.servo" || place.Entry == "physics.hydraulic") )
		{
			var link = settings.AddChild<Panel>( "part-reset" );
			link.AddChild<IconPanel>().Text = place.Linking ? "check_box" : "check_box_outline_blank";
			CircuitSheetPhrase.Set( link.AddChild<Label>(), "#circuit.hint.link" );
			On( link, new CircuitClick { Act = "link" } );
		}
		var family = CircuitMenu.Family( place.Entry );
		var modes = CircuitCatalog.All().Where( x => CircuitMenu.Family( x.Id ) == family ).ToList();
		// A single remaining mode is no choice.
		if ( !live && CircuitMenu.Mode( place.Entry ) is not null && modes.Count > 1 )
		{
			var choices = settings.AddChild<Panel>( "mode-choices" );
			foreach ( var option in modes )
			{
				var id = option.Id;
				var button = choices.AddChild<Label>( "mode-option" );
				CircuitSheetPhrase.Set( button, CircuitMenu.Mode( id ) );
				button.SetClass( "selected", id == place.Entry );
				On( button, new CircuitClick { Act = "mode", Name = id } );
			}
		}
		if ( !live && !place.Editing && !place.Linking && place.Chosen is not null )
		{
			var box = CircuitPlacementIdentity.Add( settings, new CircuitPlacerName { Place = place, Entry = place.Entry } );
			CircuitPlacementIdentity.Ports( box, place.Chosen );
		}
		if ( !live && !place.Editing && !place.Linking && place.Chosen is not null && !place.Chosen.IsExtension && place.Entry != "control.fading_door" )
			CircuitDistrictPicker.Add( settings, new CircuitPlacerDistrict { Place = place } );
		if ( place.Entry == "gate.player_filter" )
		{
			// The rule comes first; the listed players are picked under it.
			if ( CircuitPartSettings.For( place ) is { } filterRule )
			{
				pendingFields = settings.AddChild<UISheet>( "part-fields" );
				captionTicks = 0;
				pendingFields.Target = Game.TypeLibrary.GetSerializedObject( filterRule )
					.Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();
			}
			settings.AddChild( new CircuitPlayerPicker( place, target as CircuitPlayerFilterGate ) );
			AddTag();
			if ( !live ) Extras();
			return;
		}
		var draft = CircuitPartSettings.For( place );
		if ( draft is CircuitSoundEmitterDraft speaker )
			CircuitChoicePicker.AddSound( settings, speaker );
		if ( draft is null )
		{
			if ( single && CircuitMenu.Mode( place.Entry ) is null )
				CircuitSheetPhrase.Set( settings.AddChild<Label>( "part-note" ), "#circuit.tab.fixed" );
			AddTag();
			if ( !live ) Extras();
			return;
		}

		if ( !single && place.Chosen is not null )
			CircuitCatalogSheet.Caption( settings.AddChild<Label>( "circuit-category" ), place.Chosen.Title );
		var fields = Game.TypeLibrary.GetSerializedObject( draft )
			.Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();
		// Sandbox script properties don't expose reflection metadata. Draft fields are in UI order.
		if ( live && draft is CircuitMagnetDraft && fields.Count > 0 ) fields.RemoveAt( 0 ); // Multiple changes the ports.
		// Wired settings are listed above the fields, once the rows below name their settings.
		wiredRows = target.IsValid() ? settings.AddChild<Panel>( "part-wired-rows" ) : null;
		var sheet = settings.AddChild<UISheet>( "part-fields" );
		captionTicks = 0;
		pendingFields = sheet;
		sheet.Target = fields;
		AddTag();
		if ( !live ) Extras();
	}

	// The nameplate's tag colour, offered for every part and door fitting.
	void AddTag()
	{
		if ( !HasLiveFields( place ) ) return;
		var draft = new CircuitTagDraft { Values = new CircuitDraftValues( place ) };
		pendingTag = settings.AddChild<UISheet>( "part-tag" );
		pendingTag.Target = Game.TypeLibrary.GetSerializedObject( draft )
			.Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();
	}

	// The actions close the placement list.
	void Extras()
	{
		if ( place.Entry != "control.fading_door" )
		{
			var edit = settings.AddChild<Panel>( "part-reset" );
			edit.AddClass( "part-edit" );
			edit.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.setting.edit_hint" );
			edit.AddChild<IconPanel>().Text = place.Editing ? "check_box" : "check_box_outline_blank";
			CircuitSheetPhrase.Set( edit.AddChild<Label>(), "#circuit.hint.edit" );
			On( edit, new CircuitClick { Act = "edit" } );
		}
		var reset = settings.AddChild<Panel>( "part-reset" );
		reset.AddClass( "part-default" );
		reset.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.setting.reset_hint" );
		reset.AddChild<IconPanel>().Text = "restart_alt";
		reset.AddChild<Label>().Text = "#circuit.hint.reset_settings";
		On( reset, new CircuitClick { Act = "reset", Stop = true } );
	}

	void Rebuild()
	{
		if ( !single && search.Text != shownSearch ) list.ScrollOffset = Vector2.Zero;
		if ( place.Entry != shownEntry || catalogRevision != CircuitExtensions.Revision() )
		{
			BuildSize();
			BuildSettings();
		}
		shownSearch = search?.Text;
		shownEntry = place.Entry;
		catalogRevision = CircuitExtensions.Revision();
		if ( single ) return;
		list.DeleteChildren( true );

		if ( !place.GatesOnly && FadingQuery( shownSearch ) )
		{
			var redirect = list.AddChild<Panel>( "circuit-row" );
			redirect.AddClass( "door-redirect" );
			redirect.AddChild<IconPanel>( "circuit-icon" ).Text = "door_front";
			CircuitSheetPhrase.Set( redirect.AddChild<Label>( "circuit-title" ), "#circuit.discover.fade" );
			On( redirect, new CircuitClick { Act = "fade" } );
		}
		string category = null;
		foreach ( var entry in place.Choices.Where( x => Listed( x, shownSearch ) ) )
		{
			if ( entry.Category != category )
			{
				category = entry.Category;
				CircuitCatalogSheet.Caption( list.AddChild<Label>( "circuit-category" ), category );
			}

			AddRow( entry );
		}
	}

	public static bool Listed( CircuitCatalogEntry entry, string search ) =>
		CircuitMenu.Visible( entry.Id ) && entry.Matches( search );

	void AddRow( CircuitCatalogEntry entry )
	{
		var row = list.AddChild<Panel>( "circuit-row" );
		row.SetClass( "selected", entry.Id == CircuitMenu.Family( place.Entry ) );
		row.AddChild<IconPanel>( "circuit-icon" ).Text = entry.Icon;
		CircuitCatalogSheet.Caption( row.AddChild<Label>( "circuit-title" ), entry.Title );
		var hint = MotionHint( shownSearch );
		if ( entry.Id == "sensor.gps" && hint is not null )
			CircuitSheetPhrase.Set( row.AddChild<Label>( "motion-match" ), hint );
		row.AddChild<IconPanel>( "circuit-check" ).Text = "check";
		On( row, new CircuitClick { Act = "row", Stop = true, Entry = entry } );
	}
}

/// <summary>
/// One scroll viewport around a full-height stack of endpoint labels.
/// </summary>
public sealed class CircuitConnectionList : Panel
{
	Panel content;

	public CircuitConnectionList()
	{
		Style.FlexDirection = FlexDirection.Column;
		Style.Width = Length.Percent( 100 );
		Style.MaxHeight = Length.Pixels( 240 );
		Style.FlexShrink = 0;
		Style.OverflowX = OverflowMode.Hidden;
		Style.OverflowY = OverflowMode.Scroll;
	}

	public void ResetRows( bool reset )
	{
		DeleteChildren( true );
		content = null;
		if ( reset ) ScrollOffset = Vector2.Zero;
	}

	public Panel Content()
	{
		if ( content is not null ) return content;
		content = AddChild<Panel>( "connection-lines" );
		content.Style.FlexDirection = FlexDirection.Column;
		content.Style.Width = Length.Percent( 100 );
		content.Style.FlexShrink = 0;
		return content;
	}

	public Label Line( string style )
	{
		var label = Content().AddChild<Label>( style );
		label.Style.Width = Length.Percent( 100 );
		label.Style.FlexShrink = 0;
		label.Style.WhiteSpace = WhiteSpace.Normal;
		return label;
	}
}


/// <summary>Draft only. Placement and edits still use the gate tool's normal host checks.</summary>
public sealed class CircuitPlayerPicker : CircuitClickPanel
{
	const int PageSize = 6;
	bool selectedOnly;
	readonly Panel tabs;
	int generation;
	readonly CircuitDraftValues values;
	readonly CircuitPlacer place;
	readonly TextEntry search;
	readonly Panel rows;
	readonly Label hint;
	string previous;
	string query;
	string roster;
	int page;
	double nextRefresh;

	// The placed filter being edited, which keeps the names of players who have left.
	readonly CircuitPlayerFilterGate part;

	public CircuitPlayerPicker( CircuitPlacer target, CircuitPlayerFilterGate placed = null )
	{
		part = placed;
		place = target;
		values = new CircuitDraftValues( target );
		AddClass( "filter-picker" );
		CircuitSheetPhrase.Set( AddChild<Label>( "circuit-category" ), "#circuit.filter.players" );
		tabs = AddChild<Panel>( "mode-choices" );
		search = AddChild<TextEntry>( "circuit-search" );
		search.Placeholder = CircuitSheetPhrase.Resolve( "#circuit.filter.search" );
		hint = AddChild<Label>( "part-note" );
		rows = AddChild<Panel>( "filter-rows" );
		Draw();
	}

	string Read() => values.Read( "Players" ) is System.Text.Json.Nodes.JsonValue node &&
		node.TryGetValue<string>( out var text ) ? text : "";

	public override void Tick()
	{
		base.Tick();
		if ( !IsVisible || place.Entry != "gate.player_filter" ) return;
		if ( search.Text != query || place.Settings != previous ) { page = 0; Draw(); }
		else if ( RealTime.Now >= nextRefresh )
		{
			nextRefresh = RealTime.Now + 1;
			if ( roster != Roster() ) Draw();
		}
	}

	static string Roster() => string.Join( ",", Connection.All.Select( p => p.SteamId.ToString() + ":" + p.DisplayName ) );

	Label ActionButton( Panel parent, string key, string style, CircuitClick click )
	{
		var button = parent.AddChild<Label>( "mode-option" );
		button.AddClass( style );
		CircuitSheetPhrase.Set( button, key );
		click.Stop = true;
		On( button, click );
		return button;
	}

	protected override void Run( CircuitClick click )
	{
		// A row drawn before the last redraw does nothing.
		if ( click.Act == "choose" )
		{
			if ( click.Index == generation ) ChoosePlayer( click.Name, click.Value );
		}
		else if ( click.Act == "all" || click.Act == "selected" )
		{
			selectedOnly = click.Act == "selected";
			page = 0;
			Draw();
		}
		else if ( click.Act == "prev" ) { page--; Draw(); }
		else if ( click.Act == "next" ) { page++; Draw(); }
	}

	public void ChoosePlayer( string id, string rule )
	{
		if ( place.Entry != "gate.player_filter" || previous != place.Settings ||
			!CircuitPlayerFilterGate.PlayerId( id ) || (rule != "+" && rule != "-" && rule != "") ) return;
		var allow = new HashSet<long>();
		var block = new HashSet<long>();
		var current = Read();
		if ( !CircuitPlayerFilterGate.ParsePlayers( current, allow, block ) ) return;
		var list = current.Split( ',' ).Where( x => x.Length > 0 && x.Substring( 1 ) != id ).ToList();
		if ( rule != "" ) list.Add( rule + id );
		if ( list.Count > CircuitPlayerFilterGate.MaxPlayers )
		{
			CircuitSheetPhrase.Set( hint, "#circuit.filter.full" );
			return;
		}
		values.Write( "Players", Json.ToNode( string.Join( ",", list ) ) );
		Draw();
	}

	void PlayerRow( Panel row, string id, string display, bool allow, bool block )
	{
		var current = generation;
		var identity = row.AddChild<Panel>( "filter-pick" );
		identity.AddChild<Image>( "filter-avatar" ).SetTexture( $"avatar:{id}" );
		var name = identity.AddChild<Label>( "filter-name" );
		name.Tokenize = false;
		name.Text = string.IsNullOrEmpty( display ) ? id : display;
		identity.Tooltip = string.IsNullOrEmpty( display ) ? id : display + " • " + id;
		On( identity, new CircuitClick { Act = "choose", Stop = true, Index = current, Name = id, Value = allow || block ? "" : "+" } );
		var actions = row.AddChild<Panel>( "filter-actions" );
		var yes = ActionButton( actions, "#circuit.filter.allow", "filter-allow",
			new CircuitClick { Act = "choose", Index = current, Name = id, Value = allow ? "" : "+" } );
		var no = ActionButton( actions, "#circuit.filter.block", "filter-block",
			new CircuitClick { Act = "choose", Index = current, Name = id, Value = block ? "" : "-" } );
		yes.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.filter.tip.allow" );
		no.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.filter.tip.block" );
		yes.AddClass( "filter-action" );
		no.AddClass( "filter-action" );
		yes.SetClass( "selected", allow );
		no.SetClass( "selected", block );
		if ( allow ) yes.Text = "✓ " + yes.Text;
		if ( block ) no.Text = "✓ " + no.Text;
		if ( allow || block ) identity.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.filter.remove" ) + " • " + identity.Tooltip;
	}

	void Draw()
	{
		generation++;
		tabs.DeleteChildren( true );
		rows.DeleteChildren( true );
		query = search.Text;
		previous = place.Settings;
		roster = Roster();
		nextRefresh = RealTime.Now + 1;
		var filter = (query ?? "").Trim();
		var allow = new HashSet<long>();
		var block = new HashSet<long>();
		if ( !CircuitPlayerFilterGate.ParsePlayers( Read(), allow, block ) )
		{
			CircuitSheetPhrase.Set( hint, "#circuit.filter.invalid" );
			return;
		}
		CircuitSheetPhrase.Set( hint, allow.Count > 0 ? "#circuit.filter.only" :
			block.Count > 0 ? "#circuit.filter.except" : "#circuit.filter.empty" );
		var all = ActionButton( tabs, "#circuit.filter.all", "filter-all", new CircuitClick { Act = "all" } );
		var selected = ActionButton( tabs, "#circuit.filter.selected", "filter-selected", new CircuitClick { Act = "selected" } );
		all.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.filter.tip.all" );
		selected.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.filter.tip.selected" );
		all.SetClass( "selected", !selectedOnly );
		selected.SetClass( "selected", selectedOnly );
		selected.Text += $" ({allow.Count + block.Count})";
		var names = new Dictionary<string, string>();
		foreach ( var peer in Connection.All )
		{
			var id = peer.SteamId.ToString();
			if ( CircuitPlayerFilterGate.PlayerId( id ) ) names[id] = peer.DisplayName ?? "";
		}
		var ids = allow.Select( n => n.ToString() ).Concat( block.Select( n => n.ToString() ) ).ToList();
		if ( !selectedOnly )
		{
			ids = names.Keys.ToList();
			if ( CircuitPlayerFilterGate.PlayerId( filter ) && !ids.Contains( filter ) ) ids.Add( filter );
		}
		// After the online list is made, so a player who has left shows only among the selected.
		foreach ( var id in ids )
			if ( part.IsValid() && !names.ContainsKey( id ) && part.NameOf( id ) is { Length: > 0 } last ) names[id] = last;
		var matches = ids.Where( id => filter == "" || id.Contains( filter ) ||
			(names.ContainsKey( id ) && names[id].IndexOf( filter, StringComparison.OrdinalIgnoreCase ) >= 0) ).ToList();
		page = Math.Clamp( page, 0, Math.Max( 0, (matches.Count - 1) / PageSize ) );
		if ( matches.Count == 0 ) CircuitSheetPhrase.Set( rows.AddChild<Label>( "part-note" ), selectedOnly ? "#circuit.filter.unselected" : "#circuit.filter.none" );
		for ( var index = page * PageSize; index < matches.Count && index < (page + 1) * PageSize; index++ )
		{
			var id = matches[index];
			if ( !long.TryParse( id, out var number ) ) continue;
			var row = rows.AddChild<Panel>( "filter-player" );
			PlayerRow( row, id, names.TryGetValue( id, out var display ) ? display : "", allow.Contains( number ), block.Contains( number ) );
		}
		if ( matches.Count <= PageSize ) return;
		var pager = rows.AddChild<Panel>( "mode-choices" );
		if ( page > 0 ) ActionButton( pager, "#circuit.filter.prev", "filter-prev", new CircuitClick { Act = "prev" } );
		pager.AddChild<Label>().Text = $"{page + 1} / {(matches.Count + PageSize - 1) / PageSize}";
		if ( (page + 1) * PageSize < matches.Count )
			ActionButton( pager, "#circuit.filter.next", "filter-next", new CircuitClick { Act = "next" } );
	}
}
