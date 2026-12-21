using Sandbox.UI;

/// <summary>
/// The searchable component list in the Circuit Component and Gate tools' settings sheet: a search
/// box, then the entries grouped by category. Clicking an entry chooses it; the chosen entry shows
/// the accent border and a check (selection never changes a row's size). It reads the shared
/// <see cref="CircuitPlacer"/> each tool owns, so both tools show exactly their own offer.
/// </summary>
public sealed class CircuitCatalogSheet : Panel
{
	readonly CircuitPlacer place;
	readonly TextEntry search;
	readonly Panel tv;
	readonly Panel settings;
	readonly bool single;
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
	bool advanced;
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

	public void ToggleAdvanced()
	{
		advanced = !advanced;
		BuildSettings();
	}

	/// <summary>
	/// Makes the sheet for the placer <paramref name="place"/> belongs to.
	/// </summary>
	public CircuitCatalogSheet( CircuitPlacer place, bool single = false )
	{
		this.place = place;
		this.single = single;
		AddClass( "circuit-catalog" );
		// The guest can mount an older catalog stylesheet. Keep the working controls
		// legible with Sandbox theme values, then let the full sheet supply its styling.
		StyleSheet.Parse( @"
			@import ""/UI/Theme.scss"";

			@mixin component-theme
			{
				.circuit-catalog {
					gap: $hud-radius-sm;
					font-size: $ui-settings-font;
					color: $ui-text;
					.circuit-tv {
						display: none;
						&.active { display: flex; }
						align-items: center;
						flex-shrink: 0;
						width: 100%;
						gap: $hud-radius-sm;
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
					.circuit-part-settings {
						flex-direction: column;
						flex-shrink: 0;
						width: 100%;
						gap: $hud-radius-sm;
						.part-fields { width: 100%; flex-shrink: 0; }
						.part-note { white-space: normal; color: $ui-text; }
						.part-reset {
							align-self: flex-end;
							align-items: center;
							max-width: 100%;
							flex-shrink: 0;
							gap: $hud-radius-sm;
							padding: $hud-radius-sm;
							color: $ui-sidebar-heading-text;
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
						gap: $hud-radius-sm;
						.mode-option {
							max-width: 100%;
							flex-shrink: 0;
							white-space: normal;
							padding: $hud-radius-sm $ui-menu-radius;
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

		if ( !single )
		{
			search = AddChild<TextEntry>( "circuit-search" );
			search.Placeholder = "#circuit.sheet.search";
		}
		tv = AddChild<Panel>( "circuit-tv" );
		connections = new CircuitConnectionList();
		connections.AddClass( "connected-ports" );
		AddChild( connections );
		settings = AddChild<Panel>( "circuit-part-settings" );
		if ( !single ) list = AddChild<Panel>( "circuit-list" );
		Rebuild();
	}

	/// <summary>
	/// Rebuilds the rows when the search text or the chosen entry changed.
	/// </summary>
	public override void Tick()
	{
		base.Tick();

		if ( search?.Text != shownSearch || place.Entry != shownEntry || catalogRevision != CircuitExtensions.Revision() ) Rebuild();
		// A receipt can arrive, expire or be consumed between aim samples.
		if ( IsVisible && (Time.NowDouble >= refreshAt || previousLoss != Receipt( observed )) )
		{
			refreshAt = Time.NowDouble + 0.12;
			RefreshConnections();
		}
		ResolveFieldNames();
		if ( slider is null ) return;
		if ( place.TvScale != displayed ) RefreshSize();
		else if ( slider.Value != position )
		{
			place.TvScale = (float)Math.Round( (double)slider.Value * 20 ) / 20f;
			RefreshSize();
		}
	}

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
		button.AddEventListener( "onclick", e =>
		{
			e.StopPropagation();
			if ( !gate.IsValid() || !gate.CanForget( id ) ) return;
			var player = Player.FindLocalPlayer();
			var inventory = player.IsValid() ? player.GetComponent<PlayerInventory>() : null;
			var gun = inventory.IsValid() ? inventory.GetWeapon<Toolgun>() : null;
			if ( gun.IsValid() && gun.GetCurrentMode() is CircuitGateTool tool && tool.Place == place )
				tool.RemoveDisconnected( gate, id );
		} );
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
				if ( other.IsValid() ) name = other.Name + " [" + id.ToString( "N" ).Substring( 0, 8 ) + "]";
			}
			var row = connections.Line( "port-link" );
			row.Text = end.Port + (inputs ? " ← " : " → ") + name + " / " + end.OtherPort;
		}
	}

	void BuildSize()
	{
		bool show = !place.GatesOnly && place.Chosen is not null && CircuitTvSize.Screen( place.Entry );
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
		size.AddEventListener( "onsubmit", () => { CommitSize(); size.Blur(); } );
		size.AddEventListener( "onblur", () => CommitSize() );
		size.AddEventListener( "onescape", () =>
		{
			size.Text = place.TvScale.ToString();
			size.Blur();
		} );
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
	int captionTicks;

	void ResolveFieldNames()
	{
		if ( pendingFields is null ) return;
		var rows = pendingFields.Descendants.Where( x => x.HasClass( "sheet-row" ) ).ToList();
		if ( rows.Count == 0 && ++captionTicks < 3 ) return;
		pendingFields = null;
		foreach ( var row in rows )
		{
			foreach ( var label in row.Children.OfType<Label>() )
			{
				if ( !label.HasClass( "label" ) || string.IsNullOrEmpty( label.Text ) ) continue;
				label.Style.WhiteSpace = WhiteSpace.Normal;
				var text = label.Text;
				var id = text.StartsWith( "#" ) ? text.Substring( 1 ) : text;
				if ( id.StartsWith( "circuit.setting.", StringComparison.Ordinal ) )
					CircuitSheetPhrase.Set( label, "#" + id );
			}
		}
	}

	void BuildSettings()
	{
		pendingFields = null;
		settings.DeleteChildren( true );
		if ( CircuitCatalog.IsExcluded( place.Entry ) ) return;
		if ( place.Entry == "physics.servo" || place.Entry == "physics.hydraulic" )
		{
			var link = settings.AddChild<Panel>( "part-reset" );
			link.AddChild<IconPanel>().Text = place.Linking ? "check_box" : "check_box_outline_blank";
			CircuitSheetPhrase.Set( link.AddChild<Label>(), "#circuit.hint.link" );
			link.AddEventListener( "onclick", () => { place.Editing = false; place.Linking = !place.Linking; BuildSettings(); } );
		}
		var family = CircuitMenu.Family( place.Entry );
		if ( CircuitMenu.Mode( place.Entry ) is not null )
		{
			var choices = settings.AddChild<Panel>( "mode-choices" );
			foreach ( var option in CircuitCatalog.All() )
			{
				if ( CircuitMenu.Family( option.Id ) != family ) continue;
				var id = option.Id;
				var button = choices.AddChild<Label>( "mode-option" );
				CircuitSheetPhrase.Set( button, CircuitMenu.Mode( id ) );
				button.SetClass( "selected", id == place.Entry );
				button.AddEventListener( "onclick", () => place.Choose( id ) );
			}
		}
		if ( !place.Editing && !place.Linking && place.Chosen is not null && !place.Chosen.IsExtension && place.Entry != "control.fading_door" )
			CircuitDistrictPicker.Add( settings, () => place.District, value => place.District = value,
				style => CircuitField.PathFor( place.Entry, style ) );
		var draft = CircuitPartSettings.For( place );
		if ( draft is CircuitSoundEmitterDraft speaker ) CircuitChoicePicker.AddSound( settings, speaker );
		if ( draft is null )
		{
			if ( single && CircuitMenu.Mode( place.Entry ) is null )
				CircuitSheetPhrase.Set( settings.AddChild<Label>( "part-note" ), "#circuit.tab.fixed" );
			Extras();
			return;
		}

		if ( !single && place.Chosen is not null )
			CircuitCatalogSheet.Caption( settings.AddChild<Label>( "circuit-category" ), place.Chosen.Title );
		var sheet = settings.AddChild<UISheet>( "part-fields" );
		var fields = Game.TypeLibrary.GetSerializedObject( draft )
			.Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();
		// Sandbox script properties don't expose reflection metadata. Draft fields are in UI order.
		var basic = CircuitPartSettings.Essential( place.Entry, fields.Count );
		captionTicks = 0;
		pendingFields = sheet;
		sheet.Target = advanced ? fields : fields.Take( basic ).ToList();
		Extras();
	}

	void Extras()
	{
		var more = settings.AddChild<Panel>( "part-reset" );
		more.AddClass( "part-advanced" );
		more.SetClass( "expanded", advanced );
		more.AddChild<IconPanel>().Text = advanced ? "expand_less" : "expand_more";
		CircuitSheetPhrase.Set( more.AddChild<Label>(), "#circuit.setting.advanced" );
		more.AddEventListener( "onclick", () => ToggleAdvanced() );
		if ( !advanced && !place.Editing ) return;
		if ( place.Entry != "control.fading_door" )
		{
			var edit = settings.AddChild<Panel>( "part-reset" );
			edit.AddChild<IconPanel>().Text = place.Editing ? "check_box" : "check_box_outline_blank";
			CircuitSheetPhrase.Set( edit.AddChild<Label>(), "#circuit.hint.edit" );
			edit.AddEventListener( "onclick", () => { place.Linking = false; place.Editing = !place.Editing; BuildSettings(); } );
		}
		if ( !advanced ) return;
		var reset = settings.AddChild<Panel>( "part-reset" );
		reset.AddChild<IconPanel>().Text = "restart_alt";
		reset.AddChild<Label>().Text = "#circuit.hint.reset_settings";
		reset.AddEventListener( "onclick", e =>
		{
			e.StopPropagation();
			place.ResetSettings();
			BuildSettings();
		} );
	}

	void Rebuild()
	{
		if ( !single && search.Text != shownSearch ) list.ScrollOffset = Vector2.Zero;
		if ( place.Entry != shownEntry || catalogRevision != CircuitExtensions.Revision() )
		{
			advanced = false;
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
			redirect.AddEventListener( "onclick", () => SelectFade() );
		}
		string category = null;
		foreach ( var entry in place.Choices.Where( x => CircuitMenu.Visible( x.Id ) && x.Matches( shownSearch ) ) )
		{
			if ( entry.Category != category )
			{
				category = entry.Category;
				CircuitCatalogSheet.Caption( list.AddChild<Label>( "circuit-category" ), category );
			}

			AddRow( entry );
		}
	}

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
		row.AddEventListener( "onclick", e =>
		{
			if ( CircuitCatalog.Find( entry.Id ) == entry ) place.Choose( entry.Id );
			e.StopPropagation();
		} );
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
