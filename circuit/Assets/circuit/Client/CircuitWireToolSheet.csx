using Sandbox.UI;
using System.Text.Json.Nodes;

/// <summary>
/// Live ports for the followed or pinned part, with a separate edit action per connection.
/// Changes to a reading refresh the existing label without interrupting interaction.
/// </summary>
public sealed class CircuitWireToolSheet : Panel
{
	// The ways to combine, those every kind takes first and then those of each kind.
	static readonly int[] ModeOrder =
	{
		CircuitCombine.Single, CircuitCombine.First, CircuitCombine.Any, CircuitCombine.All, CircuitCombine.Sum,
		CircuitCombine.Min, CircuitCombine.Max, CircuitCombine.Nearest, CircuitCombine.Join, CircuitCombine.Append
	};
	// How the aimed inputs take the picked output, as the tool lists them.
	IReadOnlyList<CircuitWireFitRow> shownFits;
	int shownFitCount;
	int shownFitRevision;
	readonly Dictionary<string, Label> fitValues = new();
	static readonly string[] PaintTitles = new string[]
	{
		"#circuit.wire.paint0", "#circuit.wire.paint1", "#circuit.wire.paint2", "#circuit.wire.paint3", "#circuit.wire.paint4",
		"#circuit.wire.paint5", "#circuit.wire.paint6", "#circuit.wire.paint7", "#circuit.wire.paint8", "#circuit.wire.paint9"
	};
	readonly CircuitWireTool tool;
	readonly List<CircuitWireEnd> ends = new();
	readonly List<CircuitWireEnd> reverse = new();
	readonly Dictionary<Guid, CircuitComponent> peers = new();
	readonly Dictionary<Guid, int> revisions = new();
	readonly Dictionary<Guid, string> peerEnds = new();
	readonly Dictionary<Guid, string> peerModes = new();
	readonly Dictionary<Guid, string> peerPaints = new();
	readonly List<Color> inks = new();
	readonly Dictionary<CircuitComponent, string> shownLabels = new();
	CircuitComponent labelPart;
	TextEntry labelEntry;
	string expectedLabel;
	readonly Dictionary<CircuitPort, Label> readings = new();
	Label frequency;
	string lastReading;
	string shownKey;
	// Names and readings longer than their window scroll on one line; the tooltip keeps the whole text.
	readonly Dictionary<Label, string> scrollFull = new();
	readonly Dictionary<Label, int> scrollWindow = new();
	CircuitPort chipPort;
	int generation;

	/// <summary>
	/// Makes the pane for <paramref name="tool"/>.
	/// </summary>
	public CircuitWireToolSheet( CircuitWireTool tool, bool direct = false )
	{
		this.tool = tool;
		AddClass( "circuit-sheet-help" );
		// A local guest may have only the stock theme. Load the addon rules last.
		StyleSheet.Parse( @"
			@import ""/UI/Theme.scss"";

			@mixin component-theme
			{
				.circuit-sheet-help {
					flex-direction: column;
					width: 100%;
					min-width: 0;
					flex-shrink: 0;
					gap: $hud-radius-sm;
					color: $ui-text;
					font-size: $ui-settings-font;
					.wire-names {
						min-width: 0;
						padding: 6px 8px;
						gap: 8px;
						label { min-width: 0; white-space: normal; }
					}
					.wire-widths.wire-thickness {
						flex-wrap: wrap;
						gap: 8px;
						.wire-choice { flex-basis: 52px; white-space: nowrap; }
					}
					.wire-link-actions {
						gap: 8px;
						.wire-choice { flex-basis: 128px; min-width: 0; max-width: 100%; }
					}
					.wire-config-title { height: auto; flex-shrink: 0; }
					.wire-choice.wire-configure, .wire-choice.wire-back, .wire-choice.wire-device {
						width: 100%;
						min-width: 0;
						padding: 8px 10px;
						gap: 8px;
						color: $ui-text-strong;
					}
					.wire-configure, .wire-back { justify-content: center; }
					.wire-device label, .wire-config-title {
						min-width: 0;
						max-width: 100%;
						white-space: nowrap;
						overflow: hidden;
					}
					.wire-config-hint, .wire-config-status {
						width: 100%;
						min-width: 0;
						flex-shrink: 0;
						white-space: normal;
						color: $ui-text-label;
					}
					.wire-config-hint {
						padding: 8px 10px;
						background-color: $ui-well;
						border-radius: $ui-menu-radius;
					}
					.wire-config-status {
						color: $color-accent;
						font-weight: 600;
						&.wire-config-error { color: $ui-text-strong; }
					}
					.wire-identity {
						width: 100%;
						min-width: 0;
						flex-direction: column;
						flex-shrink: 0;
						gap: 8px;
						.wire-caption { color: $ui-text-label; white-space: normal; }
						.wire-label {
							@include ui-text-entry;
							min-width: 0;
							width: 100%;
							min-height: $ui-menu-control-height;
							flex-shrink: 0;
							pointer-events: all;
						}
						.wire-label-actions {
							width: 100%;
							min-width: 0;
							flex-shrink: 0;
							flex-wrap: wrap;
							gap: 8px;
							.wire-choice {
								min-width: 0;
								max-width: 100%;
								flex-basis: 128px;
								flex-grow: 1;
								flex-shrink: 1;
								flex-wrap: nowrap;
								justify-content: center;
								padding: 8px;
								gap: 6px;
								label { min-width: 0; white-space: normal; }
							}
						}
						.wire-uuid-copy {
							width: 100%;
							min-height: $ui-menu-control-height;
							flex-shrink: 0;
							padding: 6px 8px;
							gap: 8px;
							align-items: center;
							justify-content: space-between;
							color: $ui-text-label;
							cursor: pointer;
							pointer-events: all;
							&:hover { color: $ui-text-strong; }
						}
						.wire-uuid {
							width: 100%;
							min-width: 0;
							flex-shrink: 0;
							font-size: 12px;
							white-space: normal;
							word-break: break-all;
							pointer-events: all;
							cursor: text;
						}
					}
					.wire-editing, .wire-pick-hint, .wire-endpoint, .wire-choice, .wire-summary, .wire-widths, .circuit-port-row {
						min-width: 0;
						max-width: 100%;
						flex-shrink: 0;
						flex-wrap: wrap;
						align-items: center;
						gap: $hud-radius-sm;
						label { min-width: 0; max-width: 100%; white-space: normal; }
					}
					.wire-editing, .wire-pick-hint {
						flex-direction: column;
						align-items: flex-start;
						padding: $hud-radius-sm;
						color: $ui-text-strong;
						background-color: $ui-popup-bg;
						border-radius: $ui-menu-radius;
						white-space: normal;
					}
					.wire-choice {
						color: $ui-text-strong;
						min-height: $ui-menu-control-height;
						padding: $hud-radius-sm;
						border-radius: $ui-menu-radius;
						background-color: $ui-well;
						pointer-events: all;
						cursor: pointer;
						&:hover { background-color: $ui-hover-fill; }
						&.wire-selected, &.wire-save { @include ui-selected( $ui-catalog-selected-bg ); border: 1px solid $color-accent; }
					}
					.wire-endpoint {
						width: 100%;
						.circuit-end-part { flex-grow: 0; color: $ui-text-strong; }
						.wire-end-id { color: $ui-text-label; }
						.wire-link-actions { flex-wrap: wrap; gap: $hud-radius-sm; width: 100%; }
					}
					.circuit-port-row {
						width: 100%;
						color: $ui-text;
						background-color: $ui-well;
						border: 1px solid transparent;
						border-radius: $ui-menu-radius;
						padding: $hud-radius-sm;
						pointer-events: all;
						&.wire-selectable { cursor: pointer; }
						&.wire-selectable:hover { background-color: $ui-hover-fill; border-color: $color-accent; }
						&.pending, &.wire-current { border-color: $color-accent; background-color: $ui-blue-soft; }
						&.wire-compatible .port-direction { color: $ui-sidebar-heading-text; }
						&.wire-incompatible .port-direction { color: $ui-text-muted; }
						.wire-compat { color: $ui-sidebar-heading-text; }
						&.wire-refused { background-color: transparent; border-color: $ui-hover-fill; }
						.wire-note, .wire-becomes { width: 100%; white-space: normal; color: $ui-text-label; }
						.wire-becomes { color: $ui-text-strong; }
						.wire-unknown { display: none; }
					}
					.circuit-port-name, .circuit-end-part, .circuit-end-port, .wire-reading, .wire-edit-from, .wire-edit-to {
						min-width: 0;
						max-width: 100%;
						white-space: nowrap;
						overflow: hidden;
						pointer-events: all;
					}
					.wire-reading, .wire-pin-title { color: $ui-text-strong; font-weight: 600; }
					.wire-pin-title { margin-left: auto; }
				}
				.wire-dots { flex-shrink: 0; flex-wrap: wrap; align-items: center; gap: 3px; max-width: 100%; }
				.wire-dot { width: 10px; height: 10px; flex-shrink: 0; border-radius: 5px; &.quiet { opacity: 0.35; } }
				.wire-check { background-color: $ui-well; color: $ui-text-strong; }
				.wire-paint-heading {
					align-items: center;
					justify-content: space-between;
					flex-wrap: wrap;
					gap: $hud-radius-sm;
					.wire-value { min-width: 0; white-space: normal; color: $ui-text; }
				}
				.wire-palette-row {
					gap: $hud-radius-sm;
					.wire-swatch { min-height: $ui-menu-control-height; align-items: stretch; }
					.wire-pigment { border-radius: $hud-radius-sm; }
				}
				.wire-thickness {
					width: 100%;
					flex-shrink: 0;
					gap: $hud-radius-sm;
					.wire-choice {
						flex-grow: 1;
						flex-basis: 0;
						min-height: $ui-menu-control-height;
						align-items: center;
						justify-content: center;
						color: $ui-text;
						background-color: $ui-well;
						border-radius: $ui-menu-radius;
						border: 1px solid transparent;
						pointer-events: all;
						cursor: pointer;
						&:hover { background-color: $ui-hover-fill; }
						&.wire-selected { border-color: $color-accent; @include ui-selected( $ui-catalog-selected-bg ); }
					}
				}
				.wire-batch {
					flex-direction: column;
					flex-shrink: 0;
					width: 100%;
					font-size: $ui-settings-font;
					color: $ui-text;
					gap: $hud-radius-sm;
					.batch-actions, .batch-target { gap: $hud-radius-sm; }
					.batch-target {
						padding: $hud-radius-sm;
						border: 1px solid $ui-well;
						border-radius: $ui-menu-radius;
					}
					.wire-summary, .wire-choice, .batch-apply {
						align-items: center;
						gap: $hud-radius-sm;
						min-height: $ui-menu-control-height;
						white-space: normal;
						label { min-width: 0; white-space: normal; }
					}
					.wire-summary, .batch-apply { justify-content: space-between; }
					.batch-title { flex-grow: 1; color: $ui-text-strong; }
					.batch-count, .batch-index { color: $ui-sidebar-heading-text; font-weight: 700; }
					.wire-choice, .batch-apply {
						background-color: $ui-well;
						border-radius: $ui-menu-radius;
						border: 1px solid transparent;
						pointer-events: all;
						cursor: pointer;
						&:hover { background-color: $ui-hover-fill; }
					}
					.wire-choice { padding: $hud-radius-sm; }
					.wire-unavailable { pointer-events: none; }
					.batch-input.wire-selected, .batch-apply { border-color: $color-accent; }
					.batch-apply, .batch-apply:hover { @include ui-selected( $ui-catalog-selected-bg ); .batch-count, .wire-toggle { color: $ui-selected-text; } }
					.batch-remove { min-width: $ui-menu-control-height; justify-content: center; }
					.batch-actions .wire-choice { flex-grow: 1; justify-content: center; }
				}
			}

			@import ""/UI/Theme/Apply.scss"";
		", true );
		StyleSheet.Load( "/circuit/Client/CircuitToolSheets.scss" );
		StyleSheet.Load( "/circuit/Client/CircuitWireToolSheet.scss" );
		if ( !direct ) Rebuild();
	}

	/// <summary>
	/// Rebuilds the rows when the aimed part, its wire ends or the step changed.
	/// </summary>
	public override void Tick()
	{
		base.Tick();
		ScrollNames();

		// Pointing at the tool menu or typing in it must not move the tool to another device.
		var typing = false;
		foreach ( var field in Descendants.OfType<TextEntry>() ) typing |= field.HasFocus;
		if ( IsVisible && tool.IsValid() && (typing || HasHovered || AncestorsAndSelf.Any( x => x.HasClass( "menu-wrapper" ) && x.HasHovered )) ) tool.HoldPanel( typing );
		if ( pickingDevice ) { TickPicker(); return; }
		if ( configured is not null ) { TickConfig(); return; }
		var key = Key();
		if ( key != shownKey || chipPort != FirstChipPort( tool.SheetPart ) || PeersChanged() ||
			shownFits != tool.Fits || shownFitCount != tool.Fits.Count ) Rebuild();
		else
		{
			UpdateReadings();
			if ( shownFitRevision != tool.FitRevision ) ShowFits();
		}
	}

	GameObject inspectorHost;

	internal static CircuitWireToolSheet Inspect( CircuitWireTool tool, CircuitComponent part )
	{
		var draft = CircuitCatalogSheet.LiveDraft( part );
		if ( draft is null || !Game.ActiveScene.Camera.IsValid() ) return null;
		var go = new GameObject( false, "circuit_wire_inspector" );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		go.NetworkMode = NetworkMode.Never;
		try
		{
			var screen = go.AddComponent<ScreenPanel>();
			screen.ZIndex = 100;
			go.Enabled = true;
			var shade = screen.GetPanel().AddChild<Panel>( "wire-inspector-shade" );
			shade.StyleSheet.Parse( @"
				@import ""/UI/Theme.scss"";
				@mixin component-theme {
					.wire-inspector-shade {
						width: 100%; height: 100%; align-items: center; justify-content: center;
						background-color: rgba(0,0,0,0.45);
						pointer-events: all;
						.wire-inspector-card {
							flex-direction: column; width: 520px; min-width: 0; max-width: 92%; min-height: 0; max-height: 86%;
							padding: 12px 14px; border-radius: $ui-menu-radius;
							.circuit-sheet-help { gap: 8px; }
							background-color: $ui-popup-bg-light; color: $ui-text;
							overflow-y: scroll; overflow-x: hidden; scrollbar-gutter: stable;
							pointer-events: all;
						}
					}
				}
				@import ""/UI/Theme/Apply.scss"";", true );
			var card = shade.AddChild<Panel>( "wire-inspector-card" );
			var view = card.AddChild( new CircuitWireToolSheet( tool, true ) );
			view.inspectorHost = go;
			view.ShowConfig( part, draft );
			view.AcceptsFocus = true;

			view.Focus();
			return view;
		}
		catch
		{
			go.Destroy();
			throw;
		}
	}

	public override bool WantsMouseInput() => inspectorHost.IsValid() || base.WantsMouseInput();

	internal void Dismiss()
	{
		var go = inspectorHost;
		if ( go is null ) return;
		inspectorHost = null;
		generation++;
		configDraft = null;
		submitted = null;
		if ( tool.IsValid() ) tool.InspectorClosed( this );
		if ( HasFocus ) Blur();
		if ( go.IsValid() && !go.IsDestroyed ) go.Destroy();
	}

	public override void OnDeleted()
	{
		Dismiss();
		base.OnDeleted();
	}

	CircuitComponent configured;
	internal CircuitComponent GuideTarget => configured;
	CircuitPlacer configDraft;
	CircuitCatalogSheet configSheet;
	Label configStatus;
	Label configTitle;
	bool hasFields, shownSecret;
	Guid configId, configObject, configInstaller;
	static Guid Installer( CircuitComponent part ) => part is CircuitDoorDevice door ? door.MapInstaller : Guid.Empty;
	Connection configOwner;
	string baseline, observed, submitted;
	double due;

	// Draft writes replace complete top-level properties, including lists of players.
	// Never send an unchanged property copied from the device.
	public static string Changes( string before, string after )
	{
		if ( before == after || string.IsNullOrEmpty( after ) ) return null;
		try
		{
			if ( JsonNode.Parse( string.IsNullOrEmpty( before ) ? "{}" : before ) is not JsonObject previous ||
				JsonNode.Parse( after ) is not JsonObject next ) return null;
			var patch = new JsonObject();
			foreach ( var pair in next )
			{
				var value = pair.Value?.ToJsonString();
				if ( value == previous[pair.Key]?.ToJsonString() ) continue;
				patch[pair.Key] = value is null ? null : JsonNode.Parse( value );
			}
			return patch.Count == 0 ? null : patch.ToJsonString();
		}
		catch { return null; }
	}

	bool pickingDevice;
	int scanAt;
	int pageEnd;
	int listed;
	Panel moreDevices;

	bool Busy() => tool.Connecting || tool.Editing || tool.Matching || tool.Configuring;

	void ConfigureButton()
	{
		var version = generation;
		var displayed = tool.SheetPart;
		var button = ActionRow( "tune", "#circuit.wire.configure_device", new CircuitWireCommand { Act = "configure", Version = version, Part = displayed } );
		button.AddClass( "wire-configure" );
		button.SetClass( "wire-selected", !Busy() );
		button.Tooltip = CircuitSheetPhrase.Resolve( Busy() ? "#circuit.wire.configure_busy" : "#circuit.wire.configure_help" );
		if ( Busy() ) CircuitSheetPhrase.Set( AddChild<Label>( "wire-config-hint" ), "#circuit.wire.configure_busy" );
	}

	void PickDevice()
	{
		var version = ++generation;
		DeleteChildren( true );
		pickingDevice = true;
		listed = scanAt = 0;
		pageEnd = 12;
		moreDevices = null;
		ActionRow( "arrow_back", "#circuit.wire.back", new CircuitWireCommand { Act = "back", Version = version } ).AddClass( "wire-back" );
		CircuitSheetPhrase.Set( AddChild<Label>( "circuit-section" ), "#circuit.wire.choose_device" );
		configStatus = AddChild<Label>( "wire-config-hint" );
		CircuitSheetPhrase.Set( configStatus, "#circuit.wire.scan" );
	}

	// Visit a bounded slice only while the picker is open. Recheck every selection at click time.
	void TickPicker()
	{
		if ( !tool.IsValid() || !tool.Active || tool.IsProxy || !ConfigVisible() || Busy() )
		{
			pickingDevice = false;
			if ( tool.IsValid() ) Rebuild();
			return;
		}
		if ( scanAt < 0 || moreDevices.IsValid() ) return;
		var registry = CircuitWireRegistry.State();
		var version = generation;
		for ( int n = 0; n < 48 && scanAt < registry.Ids.Count && listed < pageEnd; n++ )
		{
			var id = registry.Ids[scanAt++];
			if ( !registry.Single.TryGetValue( id, out var part ) || !tool.CanInspect( part ) ||
				!CircuitCatalogSheet.Configurable( part ) ) continue;
			AddDevice( version, part );
			listed++;
		}
		if ( scanAt >= registry.Ids.Count )
		{
			scanAt = -1;
			if ( listed == 0 ) CircuitSheetPhrase.Set( configStatus, "#circuit.wire.no_devices" );
			else configStatus.Text = "";
		}
		else if ( listed == pageEnd )
		{
			configStatus.Text = "";
			moreDevices = ActionRow( "expand_more", "#circuit.wire.more_devices", new CircuitWireCommand { Act = "more", Version = version } );
			moreDevices.AddClass( "wire-more-devices" );
		}
	}

	void AddDevice( int version, CircuitComponent part )
	{
		var row = AddChild<Panel>( "wire-choice" );
		row.AddClass( "wire-device" );
		row.Tooltip = part.WireUUID;
		var title = row.AddChild<Label>();
		ScrollText( title, PartTitle( part ) + " · " + part.WireUUID.Substring( 0, 8 ), TitleWindow );
		On( row, new CircuitWireCommand { Act = "device", Version = version, Part = part } );
	}

	void OpenConfig( int version, CircuitComponent part )
	{
		if ( version != generation || tool.SheetPart != part || !part.IsValid() || tool.Configuring ||
			tool.Connecting || tool.Editing || tool.Matching ) return;
		var draft = CircuitCatalogSheet.LiveDraft( part );
		if ( draft is null ) return;
		ShowConfig( part, draft );
	}

	void ShowConfig( CircuitComponent part, CircuitPlacer draft )
	{
		configured = part;
		configId = part.Id;
		configObject = part.GameObject.Id;
		configOwner = part.Owner;
		configInstaller = Installer( part );
		configDraft = draft;
		baseline = observed = draft.Settings;
		shownSecret = part is CircuitConstant { Secret: true };
		var session = ++generation;
		labelPart = null;
		labelEntry = null;
		DeleteChildren( true );
		SetClass( "motion-sheet", false );
		ActionRow( "arrow_back", "#circuit.wire.back", new CircuitWireCommand { Act = "close-config", Version = session } ).AddClass( "wire-back" );
		configTitle = AddChild<Label>( "circuit-section" );
		configTitle.AddClass( "wire-config-title" );
		configTitle.Tokenize = false;
		ScrollText( configTitle, PartTitle( part ), TitleWindow );
		hasFields = CircuitCatalogSheet.HasLiveFields( draft );
		CircuitSheetPhrase.Set( AddChild<Label>( "wire-config-hint" ), hasFields ? "#circuit.wire.live_hint" : "#circuit.wire.label_only" );
		configStatus = AddChild<Label>( "wire-config-status" );
		configSheet = hasFields ? AddChild( new CircuitCatalogSheet( draft, true, true, part ) ) : null;
		Identity( part, null );
		for ( var parent = Parent; parent is not null; parent = parent.Parent )
			if ( parent.HasClass( "ct-body" ) ) { parent.ScrollOffset = Vector2.Zero; break; }
	}

	void CloseConfig()
	{
		if ( inspectorHost is not null ) { Dismiss(); return; }
		configured = null;
		configDraft = null;
		configSheet = null;
		configStatus = null;
		configOwner = null;
		baseline = observed = submitted = null;
		if ( tool.IsValid() ) Rebuild();
		else DeleteChildren( true );
	}

	bool ConfigVisible()
	{
		for ( Panel panel = this; panel != null; panel = panel.Parent )
		{
			if ( !panel.IsVisible ) return false;
			if ( panel.HasClass( "menu-wrapper" ) && panel.Parent != null )
				return panel.Parent.HasClass( "open" );
		}
		return true;
	}

	void ConfigFailure( string reason )
	{
		// A rejected field must never be retried as part of an unrelated change.
		if ( configSheet.IsValid() ) configSheet.Delete( true );
		if ( labelEntry.IsValid() ) labelEntry.Parent.Delete( true );
		configSheet = null;
		configDraft = null;
		submitted = null;
		CircuitSheetPhrase.Set( configStatus, reason ?? "#circuit.wire.stale" );
		configStatus.AddClass( "wire-config-error" );
	}

	void TickConfig()
	{
		if ( !tool.IsValid() || !tool.Active || tool.IsProxy || !ConfigVisible() ||
			tool.Connecting || tool.Editing || tool.Matching ) { CloseConfig(); return; }
		if ( inspectorHost is not null && (!inspectorHost.IsValid() || inspectorHost.IsDestroyed ||
			!tool.CanInspect( configured ) || configured.Id != configId || configured.GameObject.Id != configObject ||
			configured.Owner != configOwner || Installer( configured ) != configInstaller || (configDraft is not null && configured.CatalogId != configDraft.Entry)) )
		{
			Dismiss();
			return;
		}
		if ( configDraft is null ) return;
		if ( !configured.IsValid() || !configured.Active || configured.GameObject.IsDestroyed ||
			configured.Scene != tool.Scene || configured.Id != configId || configured.GameObject.Id != configObject ||
			configured.Owner != configOwner || Installer( configured ) != configInstaller || configured.CatalogId != configDraft.Entry || (hasFields && !configSheet.IsValid()) )
		{
			ConfigFailure( "#circuit.wire.stale" );
			return;
		}

		if ( configured.WireLabel != expectedLabel )
		{
			expectedLabel = configured.WireLabel;
			labelEntry.Text = expectedLabel;
			ScrollText( configTitle, PartTitle( configured ), TitleWindow );
		}
		if ( !hasFields ) return;
		// A secret's value comes and goes with the switch, so read the part again once nothing is on its way.
		if ( configured is CircuitConstant constant && constant.Secret != shownSecret && submitted is null && !tool.Configuring && observed == baseline )
		{
			OpenConfig( generation, configured );
			return;
		}
		if ( observed != configDraft.Settings )
		{
			observed = configDraft.Settings;
			due = RealTime.Now + 0.25;
			if ( observed == baseline && submitted is null ) configStatus.Text = "";
			else CircuitSheetPhrase.Set( configStatus, "#circuit.wire.updating" );
		}
		if ( submitted is not null )
		{
			if ( tool.Configuring ) return;
			if ( tool.ConfigureResult != "#circuit.wire.updated" )
			{
				ConfigFailure( tool.ConfigureResult );
				return;
			}
			baseline = submitted;
			submitted = null;
			if ( baseline == observed ) CircuitSheetPhrase.Set( configStatus, "#circuit.wire.updated" );
		}
		if ( observed == baseline || RealTime.Now < due || tool.Configuring ) return;
		var patch = Changes( baseline, observed );
		if ( patch is null )
		{
			configStatus.Text = "";
			baseline = observed;
			return;
		}
		submitted = observed;
		if ( !tool.Configure( configured, patch ) ) ConfigFailure( "#circuit.wire.stale" );
	}

	const int NameWindow = 20;
	const int TitleWindow = 32;

	void WireText( Label label, string value, int window = NameWindow )
	{
		label.Tooltip = value;
		ScrollText( label, value, window );
	}

	void ScrollText( Label label, string value, int window )
	{
		label.Tokenize = false;
		scrollFull[label] = value;
		scrollWindow[label] = window;
		label.Text = Shown( value, window );
	}

	static string Shown( string value, int window ) =>
		value.Length <= window ? value : CircuitLabelScreens.Ticker( value, window, (float)RealTime.Now );

	// Deleted rows are dropped here, so a rebuild needs nothing more.
	void ScrollNames()
	{
		List<Label> gone = null;
		foreach ( var pair in scrollFull )
		{
			if ( !pair.Key.IsValid() ) { (gone ??= new()).Add( pair.Key ); continue; }
			var text = Shown( pair.Value, scrollWindow[pair.Key] );
			if ( pair.Key.Text != text ) pair.Key.Text = text;
		}
		if ( gone is null ) return;
		foreach ( var label in gone ) { scrollFull.Remove( label ); scrollWindow.Remove( label ); }
	}

	void UpdateReadings()
	{
		var part = tool.SheetPart;
		if ( !part.IsValid() || (readings.Count == 0 && frequency is null) ) return;
		if ( !string.IsNullOrEmpty( part.Readout ) && lastReading == part.Readout ) return;
		lastReading = part.Readout;
		if ( frequency is not null ) frequency.Text = CircuitPulseGate.ReadFrequency( lastReading ) ?? "—";
		var ports = part.Ports;
		foreach ( var pair in readings )
		{
			// Until the first host sample use the local port. Never mix a partial reply with local data.
			var value = !string.IsNullOrEmpty( lastReading ) ? ValueFor( lastReading, pair.Key, ports ) :
				pair.Key.IsInput && part.IsWired( pair.Key.Id ) ? null : CircuitSecrets.Shown( part, pair.Key );
			if ( !scrollFull.TryGetValue( pair.Value, out var was ) || was != (value ?? "—") ) WireText( pair.Value, value ?? "—", TitleWindow );
		}
	}

	string Key()
	{
		var part = tool.SheetPart;
		var batch = tool.Batch;
		var current = "";
		if ( tool.Matching )
		{
			var dynamicLayout = batch.Source is CircuitMultiGate;
			foreach ( var row in batch.Rows() )
			{
				var target = row.Target;
				current += target.IsValid() ? CircuitCableView.Snapshot( target ) + "/" + target.WiredInputs + "/" + target.WireModes + ";" : "missing;";
				if ( dynamicLayout || target is CircuitMultiGate )
					current += row.Current() ? "current;" : "stale;";
			}
		}
		var draft = tool.Editing ? $"{tool.EditFrom?.Id}:{tool.EditOutput}:{tool.EditTo?.Id}:{tool.EditInput}:{tool.PickingEndpoint}:{tool.PickingSource}" : "";
		var layout = part is CircuitMultiGate gate ? gate.Slots : 0;
		var watch = $"{tool.Active}:{tool.Configuring}:{layout}:{tool.FollowAim}:{tool.Pinned?.Id}:{tool.Aimed?.Id}:{tool.Focused?.Id}:{tool.AutoOpen}:{part?.Id}:{part?.WireRevision}:{part?.WireEnds}:{part?.WireModes}:{part?.WiredInputs}:{part?.WirePaints}";
		var pick = $"{tool.Connecting}:{tool.PendingPart?.Id}:{tool.PendingPart?.WireModes}:{tool.PendingPort?.Id}:{tool.PendingPort?.IsInput}:{tool.UnwireReady}:{tool.MultipleWires}";
		return $"{watch}:{pick}:{draft}:{batch.Source.IsValid()}:{batch.Target.IsValid()}:{current}:{tool.Combine}:{tool.DraftPaint}:{tool.PortNames}:{tool.VisibleCable}:{tool.CableWidth}:{tool.SnapRoute}:{tool.Bends}:{tool.MovingBend}:{tool.Editing}:{tool.Matching}:{batch.Revision}:{tool.Locked}:{CircuitWireKeys.Version()}";
	}

	void Rebuild()
	{
		generation++;
		pickingDevice = false;
		shownKey = Key();
		shownFits = tool.Fits;
		shownFitCount = tool.Fits.Count;
		fitValues.Clear();
		SetClass( "wire-batch", tool.Matching );
		chipPort = FirstChipPort( tool.SheetPart );
		SetClass( "motion-sheet", !tool.Matching && tool.SheetPart is CircuitGps && tool.SheetPart.IsValid() );
		readings.Clear();
		peers.Clear();
		revisions.Clear();
		peerEnds.Clear();
		peerModes.Clear();
		peerPaints.Clear();
		shownLabels.Clear();
		var draftLabel = labelPart.IsValid() && labelPart == tool.SheetPart && expectedLabel == labelPart.WireLabel
			? labelEntry?.Text : null;
		labelEntry = null;
		labelPart = null;
		frequency = null;
		lastReading = null;
		DeleteChildren( true );

		// One list, the most used first. The actions always close it.
		if ( tool.Matching )
		{
			MatchToggle();
			BatchControls();
			PaintControls();
			Actions();
			return;
		}
		if ( tool.Editing ) EditControls();
		else
		{
			Steps();
			AimedPart( draftLabel );
			if ( CombineMatters() ) CombineControls();
		}
		StyleControls();
		if ( !tool.Editing ) MatchToggle();
		PaintControls();
		if ( tool.Editing ) AimedPart( draftLabel );
		Actions();
		UpdateReadings();
		ShowFits();
	}

	void MatchToggle()
	{
		var match = AddChild<Panel>( "wire-names" );
		match.AddChild<IconPanel>().Text = tool.Matching ? "check_box" : "check_box_outline_blank";
		CircuitSheetPhrase.Set( match.AddChild<Label>(), "#circuit.batch.match" );
		On( match, new CircuitWireCommand { Act = "match" } );
	}

	void Actions()
	{
		KeyRows();
		ConfigureButton();
		ActionRow( "help", "#circuit.help.full_guide", new CircuitWireCommand { Act = "help" } ).AddClass( "wire-help" );
	}

	// Combining matters for a chosen input that can take more than one source, and whenever the
	// chosen mode isn't Single, so it can't apply unseen.
	bool CombineMatters()
	{
		if ( tool.Combine != CircuitCombine.Single ) return true;
		if ( tool.PendingPort is not { IsInput: true } input ) return false;
		for ( var mode = 1; mode <= CircuitCombine.Last; mode++ )
			if ( CircuitWireTool.AcceptsMode( tool.PendingPart, input, mode ) ) return true;
		return false;
	}

	static void BatchRow( Panel row )
	{
		row.Style.FlexShrink = 0;
		row.Style.FlexWrap = Wrap.Wrap;
	}

	void BatchControls()
	{
		var batch = tool.Batch;
		if ( !batch.Source.IsValid() )
		{
			CircuitSheetPhrase.Set( AddChild<Label>( "circuit-section" ), "#circuit.batch.source" );
			return;
		}
		var rows = batch.Rows();
		var summary = AddChild<Panel>( "wire-summary" );
		BatchRow( summary );
		summary.AddChild<Label>().Text = PartTitle( batch.Source );
		summary.AddChild<IconPanel>().Text = "arrow_forward";
		CircuitSheetPhrase.Set( summary.AddChild<Label>(), "#circuit.batch.destinations" );
		summary.AddChild<Label>( "batch-count" ).Text = $"{rows.Count}/{CircuitBatch.TargetLimit}";
		if ( rows.Count < CircuitBatch.TargetLimit )
			CircuitSheetPhrase.Set( AddChild<Label>( "wire-pick-hint" ), rows.Count == 0 ? "#circuit.batch.target" : "#circuit.batch.add" );
		if ( batch.Notice is not null && batch.Notice != "#circuit.refuse.stale_preview" )
			CircuitSheetPhrase.Set( AddChild<Label>( "batch-limit" ), batch.Notice );
		if ( rows.Count == 0 ) return;

		var current = batch.AllCurrent();
		var missing = rows.Any( row => !row.Target.IsValid() );
		if ( !current )
			CircuitSheetPhrase.Set( AddChild<Label>( "batch-stale" ), missing ? "#circuit.batch.missing" : "#circuit.batch.stale" );
		var revision = batch.Revision;
		var actions = AddChild<Panel>( "batch-actions" );
		BatchRow( actions );
		if ( !missing ) BatchAction( actions, "batch-refresh", "refresh", "#circuit.batch.refresh", new CircuitWireCommand { Act = "batch-refresh", Version = revision } );
		BatchAction( actions, "batch-clear", "clear_all", "#circuit.batch.clear", new CircuitWireCommand { Act = "batch-clear", Version = revision } );

		var occupied = false;
		var index = 0;
		foreach ( var row in rows )
		{
			index++;
			if ( Destination( row, index, current, revision ) ) occupied = true;
		}
		if ( !current ) return;
		if ( occupied )
		{
			BatchAction( this, "batch-replace", "swap_horiz", "#circuit.batch.replace", new CircuitWireCommand { Act = "batch-replace", Version = revision } );
			BatchAction( this, "batch-keep", "lock", "#circuit.batch.keep", new CircuitWireCommand { Act = "batch-keep", Version = revision } );
		}
		var total = batch.TotalSelected();
		if ( total < 1 || total > CircuitBatch.InputLimit ) return;
		var apply = AddChild<Panel>( "wire-names" );
		apply.AddClass( "batch-apply" );
		BatchRow( apply );
		CircuitSheetPhrase.Set( apply.AddChild<Label>(), "#circuit.batch.apply" );
		apply.AddChild<Label>().Text = $"{total}/{CircuitBatch.InputLimit}";
		On( apply, new CircuitWireCommand { Act = "batch-apply", Version = revision } );
	}

	void BatchAction( Panel parent, string style, string icon, string phrase, CircuitWireCommand command )
	{
		var button = parent.AddChild<Panel>( "wire-choice" );
		BatchRow( button );
		button.AddClass( style );
		button.AddChild<IconPanel>().Text = icon;
		CircuitSheetPhrase.Set( button.AddChild<Label>(), phrase );
		On( button, command );
	}

	bool Destination( CircuitBatch row, int index, bool current, int revision )
	{
		var target = row.Target;
		var group = AddChild<Panel>( "batch-target" );
		group.Style.FlexDirection = FlexDirection.Column;
		group.Style.Width = Length.Percent( 100 );
		group.Style.FlexShrink = 0;
		var heading = group.AddChild<Panel>( "wire-summary" );
		BatchRow( heading );
		heading.AddChild<Label>( "batch-index" ).Text = index.ToString();
		var title = heading.AddChild<Label>( "batch-title" );
		title.Style.FlexGrow = 1;
		title.Text = target.IsValid() ? PartTitle( target ) : CircuitSheetPhrase.Resolve( "#circuit.batch.removed" );
		if ( current ) heading.AddChild<Label>().Text = row.Selected.Count.ToString();
		var remove = heading.AddChild<IconPanel>( "wire-choice" );
		remove.AddClass( "batch-remove" );
		BatchRow( remove );
		remove.Text = "close";
		remove.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.batch.remove" );
		On( remove, new CircuitWireCommand { Act = "batch-remove", Version = revision, Row = row } );
		if ( !current ) return false;
		CircuitWireEnds.Parse( row.RawEnds, true, ends );
		var occupied = false;
		foreach ( var input in target.Ports.Inputs )
		{
			var port = CircuitBatch.Match( row.Source, input );
			var choice = group.AddChild<Panel>( "wire-choice" );
			choice.AddClass( "batch-input" );
			BatchRow( choice );
			var id = input.Id;
			if ( port is null )
			{
				var compatible = row.Source.Ports.Outputs.Count( output => CircuitPort.Compatible( output, input ) );
				choice.AddChild<Label>().Text = id;
				CircuitSheetPhrase.Set( choice.AddChild<Label>(), compatible == 0 ? "#circuit.batch.none" : compatible > 1 ? "#circuit.batch.ambiguous" : "#circuit.batch.manual" );
				if ( compatible > 0 )
				{
					choice.AddClass( "batch-manual" );
					choice.SetClass( "batch-ambiguous", compatible > 1 );
					choice.AddChild<IconPanel>().Text = "touch_app";
					choice.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.batch.manual_hint" );
					On( choice, new CircuitWireCommand { Act = "batch-manual", Version = revision, Row = row, Name = id } );
				}
				else choice.AddClass( "wire-unavailable" );
			}
			else
			{
				var selected = row.Selected.Contains( id );
				choice.SetClass( "wire-selected", selected );
				choice.AddChild<IconPanel>().Text = selected ? "check_box" : "check_box_outline_blank";
				if ( Ink( row.Source, port.Id ) is { } ink ) Dot( choice, ink );
				choice.AddChild<Label>().Text = port.Id + " → " + id;
				if ( target.IsWired( id ) )
				{
					occupied = true;
					CircuitSheetPhrase.Set( choice.AddChild<Label>(), selected ? "#circuit.batch.replacing" : "#circuit.batch.occupied" );
				}
				On( choice, new CircuitWireCommand { Act = "batch-toggle", Version = revision, Row = row, Name = id } );
			}
			if ( target.IsWired( id ) )
			{
				choice.AddClass( "batch-occupied" );
				WhereItGoes( choice, input, true, owner: target );
			}
		}
		return occupied;
	}

	// Which key is being captured; null when none.
	string rebinding;

	void KeyRows()
	{
		var row = AddChild<Panel>( "wire-link-actions" );
		row.Style.FlexWrap = Wrap.Wrap;
		row.Style.FlexShrink = 0;
		foreach ( var action in CircuitWireKeys.All )
		{
			// A panel opened with middle mouse stays without it.
			if ( action == CircuitWireKeys.Keep && !tool.AutoOpen ) continue;
			var button = row.AddChild<Panel>( "wire-choice" );
			button.AddClass( $"wire-key-{action}" );
			button.AddChild<IconPanel>().Text = "keyboard";
			var label = button.AddChild<Label>();
			var phrase = rebinding == action ? "#circuit.wire.key_press"
				: action == CircuitWireKeys.Keep && tool.Locked ? "#circuit.wire.key_release" : $"#circuit.wire.key_{action}";
			label.Text = string.Format( CircuitSheetPhrase.Resolve( phrase ), CircuitWireKeys.Name( action ) );
			button.SetClass( "wire-selected", rebinding == action || action == CircuitWireKeys.Keep && tool.Locked );
			if ( CircuitWireKeys.FromGame( action ) ) continue;
			button.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.wire.key_rebind" );
			On( button, new CircuitWireCommand { Act = "key", Name = action } );
		}
	}

	// Momentary: the engine holds this one only until the next key.
	void CaptureKey( string action )
	{
		if ( rebinding is not null ) return;
		rebinding = action;
		shownKey = null;
		Input.Keyboard.Capture( pressed =>
		{
			if ( pressed.Count > 0 ) CircuitWireKeys.Rebind( action, pressed[0] );
			rebinding = null;
			if ( this.IsValid() && !IsDeleting ) shownKey = null;
		} );
	}

	// Clicks bubble to the sheet, which looks up what the clicked element does. A script reload drops any
	// callback the engine holds, but keeps these objects and runs their new code.
	readonly List<CircuitWireCommand> commands = new();
	int pruneAt = 64;

	void On( Panel on, CircuitWireCommand command )
	{
		// Dropping the dead ones for every row made a long sheet slow to build.
		if ( commands.Count >= pruneAt )
		{
			commands.RemoveAll( x => !x.On.IsValid() );
			pruneAt = Math.Max( 64, commands.Count * 2 );
		}
		command.On = on;
		commands.Add( command );
	}

	protected override void OnEvent( PanelEvent e )
	{
		var stopped = false;
		for ( var at = e.Target; !stopped && at is not null; at = at.Parent )
		{
			var command = commands.FirstOrDefault( x => x.On == at && e.Is( x.Event ) );
			if ( command is not null )
			{
				stopped = command.Stop;
				if ( stopped ) e.StopPropagation();
				Run( command );
			}
			if ( at == this ) break;
		}
		if ( !stopped && inspectorHost.IsValid() && e.Is( "onescape" ) )
		{
			e.StopPropagation();
			Dismiss();
		}
		base.OnEvent( e );
	}

	void Run( CircuitWireCommand c )
	{
		var batch = tool.IsValid() ? tool.Batch : null;
		if ( c.Act == "configure" )
		{
			if ( c.Version != generation || !tool.IsValid() || !tool.Active || tool.IsProxy || !ConfigVisible() || Busy() ) return;
			var part = tool.SheetPart;
			if ( part == c.Part && tool.CanInspect( part ) && CircuitCatalogSheet.Configurable( part ) ) OpenConfig( c.Version, part );
			else PickDevice();
		}
		else if ( c.Act == "back" )
		{
			if ( c.Version == generation ) Rebuild();
		}
		else if ( c.Act == "more" )
		{
			if ( c.Version != generation || !moreDevices.IsValid() ) return;
			moreDevices.Delete( true );
			moreDevices = null;
			pageEnd += 12;
		}
		else if ( c.Act == "device" )
		{
			if ( c.Version != generation || !pickingDevice || !ConfigVisible() || !tool.IsValid() || Busy() ) return;
			var draft = tool.CanInspect( c.Part ) ? CircuitCatalogSheet.LiveDraft( c.Part ) : null;
			if ( draft is null ) { CircuitSheetPhrase.Set( configStatus, "#circuit.wire.stale" ); return; }
			pickingDevice = false;
			ShowConfig( c.Part, draft );
		}
		else if ( c.Act == "close-config" ) { if ( c.Version == generation ) CloseConfig(); }
		else if ( c.Act == "help" ) CircuitHelpPanel.Open( tool.SheetPart?.CatalogId );
		else if ( c.Act == "match" ) { tool.CancelWire(); tool.Matching = !tool.Matching; }
		else if ( c.Act == "batch-refresh" ) { if ( batch.Revision == c.Version ) batch.RefreshTargets( false ); }
		else if ( c.Act == "batch-clear" ) { if ( batch.Revision == c.Version ) batch.ClearTargets(); }
		else if ( c.Act == "batch-replace" ) { if ( batch.Revision == c.Version && batch.AllCurrent() ) batch.RefreshTargets( true ); }
		else if ( c.Act == "batch-keep" ) { if ( batch.Revision == c.Version && batch.AllCurrent() ) batch.RefreshTargets( false ); }
		else if ( c.Act == "batch-apply" ) { if ( batch.Revision == c.Version && batch.AllCurrent() ) tool.ApplyBatch(); }
		else if ( c.Act == "batch-remove" ) { if ( batch.Revision == c.Version ) batch.RemoveTarget( c.Row ); }
		else if ( c.Act == "batch-manual" ) { if ( batch.Revision == c.Version && batch.AllCurrent() ) tool.ManualInputFor( c.Row, c.Name ); }
		else if ( c.Act == "batch-toggle" ) { if ( batch.Revision == c.Version ) c.Row.Toggle( c.Name ); }
		else if ( c.Act == "key" ) CaptureKey( c.Name );
		else if ( c.Act == "pick-source" ) tool.PickEndpoint( true );
		else if ( c.Act == "pick-target" ) tool.PickEndpoint( false );
		else if ( c.Act == "combine" ) { if ( Live( c.Version ) && !tool.Editing && !tool.Matching ) tool.Combine = c.Index; }
		else if ( c.Act == "cable" ) tool.VisibleCable = !tool.VisibleCable;
		else if ( c.Act == "width" ) tool.CableWidth = c.Size;
		else if ( c.Act == "snap" ) tool.SnapRoute = !tool.SnapRoute;
		else if ( c.Act == "bend-move" ) tool.MoveBend( c.Index );
		else if ( c.Act == "bend-drop" ) tool.RemoveBend( c.Index );
		else if ( c.Act == "bend-undo" ) tool.UndoBend();
		else if ( c.Act == "route-save" ) tool.SaveRoute();
		else if ( c.Act == "cancel" ) tool.CancelWire();
		else if ( c.Act == "auto-open" ) tool.AutoOpen = !tool.AutoOpen;
		else if ( c.Act == "port-names" ) tool.PortNames = !tool.PortNames;
		else if ( c.Act == "swatch" ) tool.DraftPaint = c.Index;
		else if ( c.Act == "follow" ) tool.FollowAim = !tool.FollowAim;
		else if ( c.Act == "pin" )
		{
			if ( tool.Focused != c.Part || tool.Pinned != c.Peer ) return;
			if ( c.Flag ) tool.Unpin();
			else tool.TogglePin();
		}
		else if ( c.Act == "label-save" ) SubmitLabel( c.Version, c.Part, expectedLabel, c.Entry, false );
		else if ( c.Act == "label-clear" ) SubmitLabel( c.Version, c.Part, expectedLabel, c.Entry, true );
		else if ( c.Act == "label-revert" ) { c.Entry.Text = expectedLabel ?? ""; c.Entry.Blur(); }
		else if ( c.Act == "copy" )
		{
			if ( IdentityCurrent( c.Version, c.Part ) && c.Part.WireUUID == c.Id.Text ) c.Offer.Offer( c.Part.WireUUID );
		}
		else if ( c.Act == "input-mode" )
		{
			if ( !Live( c.Version ) || tool.SheetPart != c.Part || !c.Part.IsValid() || tool.Editing || tool.Matching ||
				c.Part.Ports.FindInput( c.Port.Id ) != c.Port || !CircuitWireTool.AcceptsMode( c.Part, c.Port, c.Index ) ) return;
			// Selecting a mode never sends a link or changes the pending port.
			tool.Combine = c.Index;
		}
		else if ( c.Act == "port" )
		{
			var part = c.Part;
			if ( !Live( c.Version ) || !part.IsValid() || !part.Active || part.GameObject.IsDestroyed || part != tool.SheetPart ) return;
			var actual = c.Port.IsInput ? part.Ports.FindInput( c.Port.Id ) : part.Ports.FindOutput( c.Port.Id );
			if ( actual != c.Port || tool.Matching || (tool.Editing && !tool.PickingEndpoint) ) return;
			tool.SelectPort( part, c.Port );
		}
		else if ( c.Act == "wire-edit" || c.Act == "wire-remove" )
		{
			// Part is the wire's source, Peer its target, Name its output, Input its input.
			if ( !Live( c.Version ) || Peer( c.SourceId ) != c.Part || Peer( c.TargetId ) != c.Peer ||
				tool.SheetPart != (c.Flag ? c.Peer : c.Part) || CircuitCableView.Snapshot( c.Peer ) != c.Snapshot ) return;
			if ( c.Act == "wire-edit" ) tool.EditRoute( c.Peer, c.Input, c.Snapshot, c.Part, c.Name );
			else tool.Disconnect( c.Peer, c.Input, c.Snapshot, c.Part, c.Name );
		}
	}

	Panel ActionRow( string icon, string label, CircuitWireCommand command )
	{
		var row = AddChild<Panel>( "wire-choice" );
		row.AddChild<IconPanel>().Text = icon;
		CircuitSheetPhrase.Set( row.AddChild<Label>(), label );
		On( row, command );
		return row;
	}

	void EditControls()
	{
		var header = AddChild<Panel>( "wire-editing" );
		if ( Ink( tool.EditFrom, tool.EditOutput ) is { } edited ) Dot( header, edited );
		WireText( header.AddChild<Label>( "wire-edit-from" ), EndpointText( tool.EditFrom, tool.EditOutput ), TitleWindow );
		WireText( header.AddChild<Label>( "wire-edit-to" ), "→ " + EndpointText( tool.EditTo, tool.EditInput ), TitleWindow );
		var source = ActionRow( "logout", "#circuit.route.source", new CircuitWireCommand { Act = "pick-source" } );
		source.AddClass( "wire-edit-source" );
		source.SetClass( "wire-selected", tool.PickingEndpoint && tool.PickingSource );
		var target = ActionRow( "login", "#circuit.route.destination", new CircuitWireCommand { Act = "pick-target" } );
		target.AddClass( "wire-edit-target" );
		target.SetClass( "wire-selected", tool.PickingEndpoint && !tool.PickingSource );
		if ( tool.PickingEndpoint )
			CircuitSheetPhrase.Set( AddChild<Label>( "wire-pick-hint" ), tool.PickingSource ? "#circuit.hint.pick_output" : "#circuit.hint.pick_input" );
	}

	string EndpointText( CircuitComponent part, string port )
	{
		if ( !part.IsValid() ) return "?";
		return PartTitle( part ) + "." + port + " · " + part.GameObject.Id.ToString( "N" ).Substring( 0, 8 );
	}

	void PaintControls()
	{
		var header = AddChild<Panel>( "wire-line" );
		header.AddClass( "wire-paint-heading" );
		CircuitSheetPhrase.Set( header.AddChild<Label>( "circuit-section" ), "#circuit.setting.wire_paint" );
		CircuitSheetPhrase.Set( header.AddChild<Label>( "wire-value" ), PaintTitles[tool.DraftPaint] );
		for ( var i = 0; i < 10; i += 5 )
		{
			var row = AddChild<Panel>( "wire-line" );
			row.AddClass( "wire-palette-row" );
			for ( var j = i; j < i + 5; j++ ) Swatch( row, j );
		}
	}

	static void ShowMode( Panel row, int mode )
	{
		if ( mode > 0 && mode <= CircuitCombine.Last )
			CircuitSheetPhrase.Set( row.AddChild<Label>( "wire-mode" ), CircuitCombine.Phrase( mode ) );
	}

	// The kind whose own ways start at this mode, for the headings.
	static CircuitType? ModeKind( int mode ) => mode switch
	{
		CircuitCombine.Any => CircuitType.Bool,
		CircuitCombine.Sum => CircuitType.Number,
		CircuitCombine.Nearest => CircuitType.Entity,
		CircuitCombine.Join => CircuitType.String,
		CircuitCombine.Append => CircuitType.Array,
		_ => null
	};

	// Whether the fit rows are about this side of the part: its inputs when an output is picked, its
	// outputs when an input is, and the same while an end of a wire is being moved.
	bool FitsApply( CircuitComponent part, bool inputs )
	{
		if ( tool.Fits.Count == 0 ) return false;
		if ( tool.Editing )
			return tool.PickingEndpoint && inputs != tool.PickingSource && part != (tool.PickingSource ? tool.EditTo : tool.EditFrom);
		return tool.PendingPort is { } picked && inputs != picked.IsInput && part != tool.PendingPart;
	}

	int FitPlace( string input )
	{
		for ( var i = 0; i < tool.Fits.Count; i++ )
			if ( tool.Fits[i].Input == input ) return i;
		return tool.Fits.Count;
	}

	// The aimed inputs in the order they take the picked end: exact, converted, then refused.
	List<CircuitPort> Inputs( CircuitComponent part, bool settings )
	{
		var inputs = part.Ports.Inputs.Where( x => x.IsSetting == settings ).ToList();
		return FitsApply( part, true ) ? inputs.OrderBy( x => FitPlace( x.Id ) ).ToList() : inputs;
	}

	IReadOnlyList<CircuitPort> Outputs( CircuitComponent part ) =>
		FitsApply( part, false ) ? part.Ports.Outputs.OrderBy( x => FitPlace( x.Id ) ).ToList() : part.Ports.Outputs;

	void ShowFit( Panel row, CircuitPort port )
	{
		var at = FitPlace( port.Id );
		if ( at >= tool.Fits.Count ) return;
		var fit = tool.Fits[at];
		row.SetClass( "wire-converted", fit.Kind == CircuitWireFitKind.Converted );
		row.SetClass( "wire-refused", fit.Kind == CircuitWireFitKind.Refused );
		if ( fit.Note is not null ) CircuitSheetPhrase.Set( row.AddChild<Label>( "wire-note" ), "#" + fit.Note );
		if ( fit.Kind != CircuitWireFitKind.Refused ) fitValues[port.Id] = row.AddChild<Label>( "wire-becomes" );
	}

	// What the output holds and what each input would read from it, as the host last answered.
	void ShowFits()
	{
		shownFitRevision = tool.FitRevision;
		foreach ( var fit in tool.Fits )
		{
			if ( !fitValues.TryGetValue( fit.Input, out var label ) ) continue;
			label.Tokenize = false;
			label.Text = fit.Now == fit.Becomes ? fit.Becomes : $"{fit.Now} → {fit.Becomes}";
			label.SetClass( "wire-unknown", string.IsNullOrEmpty( fit.Becomes ) );
		}
	}

	void CombineControls()
	{
		var mode = tool.Combine;
		CircuitSheetPhrase.Set( AddChild<Label>( "circuit-section" ), "#circuit.wire.combine" );
		var input = tool.PendingPort;
		var version = generation;
		var group = AddChild<Panel>( "wire-modes" );
		foreach ( var i in ModeOrder )
		{
			var index = i;
			var chosen = input is { IsInput: true };
			// A chosen input lists only what it can do; without one each kind has its own heading.
			if ( chosen && !CircuitCombine.Valid( i, input ) ) continue;
			if ( !chosen && ModeKind( i ) is { } kind )
			{
				group = AddChild<Panel>( "wire-modes" );
				CircuitSheetPhrase.Set( group.AddChild<Label>( "wire-kind" ), CircuitTypes.Phrase( kind ) );
			}
			var choice = group.AddChild<Panel>( "wire-choice" );
			choice.AddClass( "wire-combine" );
			CircuitSheetPhrase.Set( choice.AddChild<Label>(), CircuitCombine.Phrase( i ) );
			choice.SetClass( "wire-selected", mode == i );
			if ( input is { IsInput: true } && !CircuitWireTool.AcceptsMode( tool.PendingPart, input, i ) )
			{
				choice.AddClass( "wire-unavailable" );
				continue;
			}
			On( choice, new CircuitWireCommand { Act = "combine", Version = version, Index = index } );
		}
	}

	void StyleControls()
	{
		var cable = AddChild<Panel>( "wire-names" );
		cable.AddChild<IconPanel>().Text = tool.VisibleCable ? "check_box" : "check_box_outline_blank";
		CircuitSheetPhrase.Set( cable.AddChild<Label>(), "#circuit.setting.visible_cable" );
		On( cable, new CircuitWireCommand { Act = "cable" } );
		if ( tool.VisibleCable )
		{
			CircuitSheetPhrase.Set( AddChild<Label>( "circuit-section" ), "#circuit.route.width" );
			var width = AddChild<Panel>( "wire-widths" );
			width.AddClass( "wire-thickness" );
			foreach ( var size in new[] { 0.05f, 0.1f, 0.2f, 0.4f, 0.8f } )
			{
				var choice = width.AddChild<Label>( "wire-choice" );
				choice.SetClass( "wire-selected", tool.CableWidth == size );
				choice.Text = $"{size:0.##}";
				On( choice, new CircuitWireCommand { Act = "width", Size = size } );
			}
		}
		var snap = AddChild<Panel>( "wire-names" );
		snap.AddChild<IconPanel>().Text = tool.SnapRoute ? "check_box" : "check_box_outline_blank";
		CircuitSheetPhrase.Set( snap.AddChild<Label>(), "#circuit.setting.snap_route" );
		On( snap, new CircuitWireCommand { Act = "snap" } );
		if ( tool.Connecting )
		{
			var summary = AddChild<Panel>( "wire-summary" );
			if ( !tool.PickingEndpoint )
				CircuitSheetPhrase.Set( summary.AddChild<Label>(), tool.MovingBend >= 0 ? "#circuit.route.move_hint" : "#circuit.route.add_hint" );
			summary.AddChild<Label>().Text = $"{tool.Bends}/16";
			for ( int i = 0; i < tool.Bends; i++ )
			{
				var index = i;
				var line = AddChild<Panel>( "wire-widths" );
				line.AddChild<Label>().Text = (index + 1).ToString();
				var move = line.AddChild<IconPanel>( "wire-choice" );
				move.Text = "open_with";
				move.SetClass( "wire-selected", tool.MovingBend == index );
				move.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.route.move" );
				On( move, new CircuitWireCommand { Act = "bend-move", Index = index } );
				var drop = line.AddChild<IconPanel>( "wire-choice" );
				drop.Text = "delete";
				drop.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.route.remove" );
				On( drop, new CircuitWireCommand { Act = "bend-drop", Index = index } );
			}
			if ( tool.Bends > 0 ) ActionRow( "undo", "#circuit.hint.undo_bend", new CircuitWireCommand { Act = "bend-undo" } );
			if ( tool.Editing ) ActionRow( "done", "#circuit.route.save", new CircuitWireCommand { Act = "route-save" } ).AddClass( "wire-save" );
			ActionRow( "close", tool.Editing ? "#circuit.edit.cancel" : "#circuit.hint.wire_cancel", new CircuitWireCommand { Act = "cancel" } ).AddClass( "wire-cancel" );
		}
		var names = AddChild<Panel>( "wire-names" );
		names.AddChild<IconPanel>( "wire-toggle" ).Text = tool.PortNames ? "check_box" : "check_box_outline_blank";
		names.AddChild<Label>().Text = "#circuit.setting.port_names";
		On( names, new CircuitWireCommand { Act = "port-names", Stop = true } );
		ActionRow( tool.AutoOpen ? "check_box" : "check_box_outline_blank", "#circuit.setting.auto_open",
			new CircuitWireCommand { Act = "auto-open" } ).AddClass( "wire-auto-open" );
	}

	// What Automatic gives the wire being made or edited; null while no output is known.
	Color? AutomaticColour()
	{
		var source = tool.Editing ? tool.EditFrom : tool.PendingPart;
		var output = tool.Editing ? tool.EditOutput : tool.PendingPort is { IsInput: false } picked ? picked.Id : null;
		return source.IsValid() && output is not null ? CircuitWireColour.Colour( CircuitWireColour.Tone( 0, source, output ) ) : null;
	}

	void Swatch( Panel row, int index )
	{
		var option = row.AddChild<Panel>( "wire-swatch" );
		var selected = tool.DraftPaint == index;
		option.SetClass( "wire-selected", selected );
		option.Tooltip = CircuitSheetPhrase.Resolve( PaintTitles[index] );
		option.Style.FlexGrow = 1;
		option.Style.PointerEvents = PointerEvents.All;

		// The native icon gives every pigment the same intrinsic size without the sheet.
		// With the theme loaded the check still overlays the full-size pigment.
		var pigment = option.AddChild<Panel>( "wire-pigment" );
		pigment.Style.BackgroundColor = index == 0 && AutomaticColour() is { } now ? now : CircuitRoute.Colour( index );
		pigment.Style.FlexGrow = 1;
		pigment.Style.AlignItems = Align.Center;
		pigment.Style.JustifyContent = Justify.Center;
		pigment.Style.PointerEvents = PointerEvents.None;
		var check = pigment.AddChild<IconPanel>( "wire-check" );
		check.Text = "check";
		check.Style.Opacity = selected ? 1f : 0f;
		check.Style.PointerEvents = PointerEvents.None;
		On( option, new CircuitWireCommand { Act = "swatch", Index = index, Stop = true } );
	}

	void Steps()
	{
		var title = AddChild<Panel>( "wire-line" );
		title.AddChild<Label>( "circuit-section" ).Text = "#circuit.sheet.wiring";
		AddStep( 1, tool.AutoOpen || tool.Aimed.IsValid() ? "#circuit.sheet.step_pick" : "#circuit.sheet.step_open", !tool.Connecting );
		AddStep( 2, "#circuit.sheet.step_other", tool.Connecting );
		AddStep( 3, tool.MultipleWires ? "#circuit.refuse.multiple" : "#circuit.sheet.step_unwire", tool.UnwireReady );
	}

	void AddStep( int number, string phrase, bool on )
	{
		var row = AddChild<Panel>( "circuit-step" );
		row.SetClass( "on", on );
		row.AddChild<Label>( "circuit-step-num" ).Text = $"{number}.";
		CircuitSheetPhrase.Set( row.AddChild<Label>( "circuit-step-text" ), phrase );
	}

	void AimedPart( string draftLabel )
	{
		var follow = ActionRow( tool.FollowAim ? "check_box" : "check_box_outline_blank", "#circuit.setting.follow",
			new CircuitWireCommand { Act = "follow" } );
		follow.AddClass( "wire-follow" );
		var aimed = tool.Focused;
		var pinned = tool.Pinned;
		if ( aimed.IsValid() || pinned.IsValid() )
		{
			var unpin = pinned.IsValid() && (!tool.FollowAim || !aimed.IsValid() || aimed == pinned);
			var pin = ActionRow( "push_pin", unpin ? "#circuit.hint.unpin" : "#circuit.hint.pin",
				new CircuitWireCommand { Act = "pin", Part = aimed, Peer = pinned, Flag = unpin } );
			pin.AddClass( "wire-pin" );
			pin.SetClass( "wire-selected", unpin );
			pin.AddChild<Label>( "wire-pin-title" ).Text = PartTitle( unpin ? pinned : aimed );
		}
		var part = tool.SheetPart;
		AddChild<Label>( "circuit-section" ).Text = part.IsValid() ? PartTitle( part ) : "#circuit.sheet.no_part";
		if ( !part.IsValid() ) return;

		if ( part is CircuitPulseGate ) frequency = AddFrequency( this, null );
		Ports( part, Inputs( part, false ), true );
		Ports( part, Outputs( part ), false );
		// Inputs that replace a setting are optional, so they come last under their own heading.
		var replaced = Inputs( part, true );
		if ( replaced.Count > 0 )
		{
			var heading = AddChild<Label>( "circuit-section" );
			heading.AddClass( "wire-settings-heading" );
			CircuitSheetPhrase.Set( heading, "#circuit.wire.settings" );
			Ports( part, replaced, true );
		}
		Identity( part, draftLabel );
	}

	void Identity( CircuitComponent part, string draftLabel )
	{
		var version = generation;
		labelPart = part;
		expectedLabel = part.WireLabel;
		var box = AddChild<Panel>( "wire-identity" );
		CircuitSheetPhrase.Set( box.AddChild<Label>( "wire-caption" ), "#circuit.wire.label" );
		var entry = box.AddChild<TextEntry>( "wire-label" );
		labelEntry = entry;
		entry.MaxLength = 48;
		entry.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.wire.label_help" );
		// The name shown until a tag is typed; it is never put in the field as text.
		entry.Placeholder = CircuitLabelScreens.DefaultName( part ) ?? CircuitSheetPhrase.Resolve( "#circuit.wire.label_hint" );
		entry.Text = draftLabel ?? expectedLabel ?? "";
		var actions = box.AddChild<Panel>( "wire-label-actions" );
		var save = actions.AddChild<Panel>( "wire-choice" );
		save.AddClass( "wire-label-save" );
		save.AddChild<IconPanel>().Text = "save";
		CircuitSheetPhrase.Set( save.AddChild<Label>(), "#circuit.wire.rename" );
		var clear = actions.AddChild<Panel>( "wire-choice" );
		clear.AddClass( "wire-label-clear" );
		clear.AddChild<IconPanel>().Text = "clear";
		CircuitSheetPhrase.Set( clear.AddChild<Label>(), "#circuit.wire.clear_label" );
		On( save, new CircuitWireCommand { Act = "label-save", Version = version, Part = part, Entry = entry } );
		On( clear, new CircuitWireCommand { Act = "label-clear", Version = version, Part = part, Entry = entry } );
		On( entry, new CircuitWireCommand { Act = "label-save", Event = "onsubmit", Version = version, Part = part, Entry = entry } );
		On( entry, new CircuitWireCommand { Act = "label-revert", Event = "onescape", Entry = entry } );

		var copy = box.AddChild<Panel>( "wire-uuid-copy" );
		CircuitSheetPhrase.Set( copy.AddChild<Label>(), "#circuit.wire.uuid" );
		copy.AddChild<IconPanel>().Text = "content_copy";
		copy.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.wire.uuid_help" );
		var id = box.AddChild<Label>( "wire-uuid" );
		id.Selectable = true;
		id.Text = part.WireUUID;
		var offer = box.AddChild<CircuitCopyField>( "copy-field" );
		On( copy, new CircuitWireCommand { Act = "copy", Version = version, Part = part, Id = id, Offer = offer } );
	}

	bool IdentityCurrent( int version, CircuitComponent part )
	{
		if ( version != generation || !part.IsValid() || part.GameObject.IsDestroyed || labelPart != part ) return false;
		if ( configured is null ) return Live( version ) && tool.SheetPart == part;
		return configured == part && configDraft is not null && part.Id == configId && part.GameObject.Id == configObject &&
			part.Owner == configOwner && Installer( part ) == configInstaller && part.CatalogId == configDraft.Entry && tool.IsValid() && tool.CanInspect( part ) && ConfigVisible();
	}

	void SubmitLabel( int version, CircuitComponent part, string expected, TextEntry entry, bool clear )
	{
		if ( !IdentityCurrent( version, part ) || labelEntry != entry || expected != part.WireLabel ) return;
		var value = clear ? "" : CircuitComponent.CleanLabel( entry.Text );
		if ( value == (expected ?? "") || tool.Rename( part, expected, value ) )
		{
			entry.Text = value;
			entry.Blur();
		}
	}

	void Ports( CircuitComponent part, IReadOnlyList<CircuitPort> ports, bool inputs )
	{
		CircuitWireEnds.Parse( part.WireEnds ?? "", inputs, ends );
		var motion = !inputs && part is CircuitGps;
		if ( motion ) ports = CircuitMotionGroups.Ordered( ports );
		foreach ( var port in ports )
		{
			if ( motion ) MotionHeading( this, port.Id );
			var row = AddChild<Panel>( "circuit-port-row" );
			row.AddChild<IconPanel>( "port-direction" ).Text = inputs ? "login" : "logout";
			BindPort( row, part, port );
			row.SetClass( "output", !inputs );

			CircuitWireColour.Wires( part, port, ends, inks );
			PortDots( row, port, inks );
			WireText( row.AddChild<Label>( "circuit-port-name" ), port.Id );
			row.AddChild<Label>( "circuit-port-kind" ).Text = CircuitTypes.Phrase( port.Type );
			if ( inputs ) ShowMode( row, part.InputMode( port.Id ) );
			var reading = row.AddChild<Label>( "wire-reading" );
			WireText( reading, "—", TitleWindow );
			if ( motion && (port.Type == CircuitType.Vector || port.Type == CircuitType.Angle) ) reading.AddClass( "motion-reading" );
			readings[port] = reading;
			if ( FitsApply( part, inputs ) ) ShowFit( row, port );
			if ( inputs && !tool.Editing && part.IsWired( port.Id ) ) InputChoices( row, part, port );
			WhereItGoes( row, port, inputs, part );
		}
	}

	// Let a player choose how another source joins an occupied input without replacing its wire.
	void InputChoices( Panel row, CircuitComponent part, CircuitPort port )
	{
		if ( tool.PendingPort is { IsInput: true } && tool.PendingPort != port ) return;
		var version = generation;
		var current = part.InputMode( port.Id );
		Panel group = null;
		foreach ( var i in ModeOrder.Skip( 1 ) )
		{
			if ( !CircuitCombine.Valid( i, port ) || (current != 0 && current != i) ) continue;
			if ( group is null )
			{
				if ( current == CircuitCombine.Single && tool.Combine == CircuitCombine.Single )
				{
					var warning = row.AddChild<Label>( "wire-replace-warning" );
					CircuitSheetPhrase.Set( warning, "#circuit.wire.single_replace" );
					On( warning, new CircuitWireCommand { Act = "nothing", Stop = true } );
				}
				if ( CombineMatters() ) return;
				group = row.AddChild<Panel>( "wire-modes" );
				On( group, new CircuitWireCommand { Act = "nothing", Stop = true } );
				CircuitSheetPhrase.Set( group.AddChild<Label>( "wire-kind" ), "#circuit.wire.combine" );
			}
			var mode = i;
			var choice = group.AddChild<Panel>( "wire-choice" );
			choice.AddClass( "wire-input-mode" );
			choice.SetClass( "wire-selected", mode == tool.Combine );
			CircuitSheetPhrase.Set( choice.AddChild<Label>(), CircuitCombine.Phrase( mode ) );
			On( choice, new CircuitWireCommand { Act = "input-mode", Stop = true, Version = version, Part = part, Port = port, Index = mode } );
		}
	}

	bool Live( int version )
	{
		return version == generation && IsVisible && tool.IsValid() && tool.Active && !tool.IsProxy && shownKey == Key();
	}

	bool Compatible( CircuitComponent part, CircuitPort port )
	{
		return tool.WouldConnect( part, port );
	}

	// The colour a wire through this row will have, or keeps while it is edited; null while no output is known.
	Color? NewColour( CircuitComponent part, CircuitPort port )
	{
		if ( !port.IsInput ) return Ink( part, port.Id );
		if ( tool.Editing ) return Ink( tool.EditFrom, tool.EditOutput );
		return tool.Connecting && tool.PendingPort is { IsInput: false } output ? Ink( tool.PendingPart, output.Id ) : null;
	}

	Color? Ink( CircuitComponent source, string output ) =>
		source.IsValid() ? CircuitWireColour.Colour( CircuitWireColour.Tone( tool.PreviewPaint, source, output ) ) : null;

	static void Dot( Panel parent, Color colour, bool quiet = false )
	{
		var dot = parent.AddChild<Panel>( "wire-dot" );
		dot.SetClass( "quiet", quiet );
		dot.Style.BackgroundColor = colour;
	}

	// One dot for each wire at a port, in wire order; an unwired port shows its kind's colour quietly.
	internal static void PortDots( Panel row, CircuitComponent part, CircuitPort port, List<Color> inks )
	{
		CircuitWireColour.Wires( part, port, inks );
		PortDots( row, port, inks );
	}

	static void PortDots( Panel row, CircuitPort port, List<Color> inks )
	{
		var dots = row.AddChild<Panel>( "wire-dots" );
		if ( inks.Count == 0 ) Dot( dots, CircuitWireColour.Kind( port.Type ), true );
		else
			foreach ( var colour in inks ) Dot( dots, colour );
	}

	void BindPort( Panel row, CircuitComponent part, CircuitPort port )
	{
		var pending = !tool.Editing && tool.PendingPort == port && part == tool.PendingPart;
		var current = tool.Editing && (port.IsInput
			? part == tool.EditTo && port.Id == tool.EditInput
			: part == tool.EditFrom && port.Id == tool.EditOutput);
		var choosing = tool.Editing ? tool.PickingEndpoint : tool.Connecting;
		var compatible = choosing && !pending && Compatible( part, port );
		row.SetClass( "pending", pending );
		row.SetClass( "wire-current", current );
		row.SetClass( "wire-compatible", compatible );
		row.SetClass( "wire-incompatible", choosing && !compatible && !pending && !current );
		row.SetClass( "wire-selectable", !tool.Connecting || pending || compatible );
		if ( pending || current || compatible )
		{
			var icon = row.AddChild<IconPanel>( "wire-compat" );
			icon.Text = pending || current ? "check_circle" : "add_circle_outline";
			// The picked output, where it can go and the button that makes the wire share its colour.
			if ( NewColour( part, port ) is { } colour )
			{
				icon.Style.FontColor = colour;
				row.Style.BorderColor = colour;
			}
		}
		var version = generation;
		On( row, new CircuitWireCommand { Act = "port", Stop = true, Version = version, Part = part, Port = port } );
	}

	// One label per end: the other part's name phrase and a plain "/port" after it, so the
	// phrase still resolves while the port id reads as text.
	void WhereItGoes( Panel row, CircuitPort port, bool inputs, CircuitComponent part = null, CircuitComponent owner = null )
	{
		var wired = false;
		var at = 0;
		CircuitWireColour.Wires( part ?? owner, port, ends, inks );
		for ( var i = 0; i < ends.Count; i++ )
		{
			var end = ends[i];
			if ( !string.Equals( end.Port, port.Id, StringComparison.OrdinalIgnoreCase ) ) continue;
			wired = true;
			var line = part is null ? row : row.AddChild<Panel>( "wire-endpoint" );
			if ( at < inks.Count ) Dot( line, inks[at++] );
			line.AddChild<Label>( "circuit-port-arrow" ).Text = inputs ? "←" : "→";
			WireText( line.AddChild<Label>( "circuit-end-part" ), EndPartTitle( end.OtherId ) );
			WireText( line.AddChild<Label>( "circuit-end-port" ), "/" + end.OtherPort );
			if ( part is null || !Guid.TryParse( end.OtherId, out var guid ) ) continue;
			var peer = Peer( guid );
			peers[guid] = peer;
			revisions[guid] = peer?.WireRevision ?? -1;
			peerEnds[guid] = peer?.WireEnds;
			peerModes[guid] = peer?.WireModes;
			peerPaints[guid] = peer?.WirePaints;
			if ( !peer.IsValid() ) continue;
			var identity = line.AddChild<Label>( "wire-end-id" );
			identity.Text = guid.ToString( "N" ).Substring( 0, 8 );
			identity.Tooltip = peer.WireUUID;
			if ( !inputs ) ShowMode( line, peer.InputMode( end.OtherPort ) );
			if ( tool.Connecting ) continue;
			if ( inputs ) LinkActions( line, peer, end.OtherPort, part, port.Id, true );
			else LinkActions( line, part, port.Id, peer, end.OtherPort, false );
		}
		row.SetClass( "wire", wired );
		if ( !wired ) row.AddChild<Label>( "circuit-port-ends" ).Text = "#circuit.sheet.unwired";
	}

	static CircuitComponent Peer( Guid id )
	{
		return CircuitWireRegistry.State().Single.TryGetValue( id, out var peer ) && peer.IsValid() &&
			!peer.GameObject.IsDestroyed ? peer : null;
	}

	bool PeersChanged()
	{
		// Names replicate independently of topology, including route drafts and batch rows.
		foreach ( var pair in shownLabels )
			if ( !pair.Key.IsValid() || pair.Key.WireLabel != pair.Value ) return true;
		foreach ( var pair in peers )
		{
			var peer = Peer( pair.Key );
			if ( peer != pair.Value || (peer?.WireRevision ?? -1) != revisions[pair.Key] || peer?.WireEnds != peerEnds[pair.Key] ||
				peer?.WireModes != peerModes[pair.Key] || peer?.WirePaints != peerPaints[pair.Key] ) return true;
		}
		return false;
	}

	void LinkActions( Panel line, CircuitComponent source, string output, CircuitComponent target, string input, bool incoming )
	{
		if ( !target.IsWired( input ) ) return;
		// A remote destination may replicate later than its source. Never guess which
		// sibling to edit or open a replacement wire from an outdated fan-out row.
		// An incoming row's target is the part shown, whose inputs are read already.
		var links = incoming ? ends : reverse;
		if ( !incoming ) CircuitWireEnds.Parse( target.WireEnds, true, reverse );
		var id = source.GameObject.Id;
		var targetId = target.GameObject.Id;
		if ( Peer( id ) != source || Peer( targetId ) != target ) return;
		var matches = 0;
		foreach ( var link in links )
			if ( link.Port == input && link.OtherPort == output && Guid.TryParse( link.OtherId, out var from ) && from == id ) matches++;
		if ( matches != 1 ) return;
		var snapshot = CircuitCableView.Snapshot( target );
		var version = generation;
		var actions = line.AddChild<Panel>( "wire-link-actions" );
		var edit = actions.AddChild<Panel>( "wire-choice" );
		edit.AddClass( "wire-edit" );
		edit.AddChild<IconPanel>().Text = "edit";
		CircuitSheetPhrase.Set( edit.AddChild<Label>(), "#circuit.route.edit" );
		var remove = actions.AddChild<Panel>( "wire-choice" );
		remove.AddClass( "wire-disconnect" );
		remove.AddChild<IconPanel>().Text = "link_off";
		CircuitSheetPhrase.Set( remove.AddChild<Label>(), "#circuit.wire.disconnect" );
		On( edit, new CircuitWireCommand { Act = "wire-edit", Stop = true, Version = version, Part = source, Peer = target,
			SourceId = id, TargetId = targetId, Name = output, Input = input, Snapshot = snapshot, Flag = incoming } );
		On( remove, new CircuitWireCommand { Act = "wire-remove", Stop = true, Version = version, Part = source, Peer = target,
			SourceId = id, TargetId = targetId, Name = output, Input = input, Snapshot = snapshot, Flag = incoming } );
	}

	string PartTitle( CircuitComponent part )
	{
		var entry = CircuitCatalog.Find( part.CatalogId );
		var title = entry is not null ? CircuitSheetPhrase.Resolve( entry.Title ) : CircuitNames.Clean( part.GameObject.Name );
		shownLabels[part] = part.WireLabel;
		return string.IsNullOrEmpty( part.WireLabel ) ? title : title + " · " + part.WireLabel;
	}

	string EndPartTitle( string objectId )
	{
		if ( !Guid.TryParse( objectId, out var id ) ) return "?";

		var go = CircuitWireRegistry.Find( id );
		if ( go is null || go.IsDestroyed ) return "?";

		var component = go.Components.Get<CircuitComponent>( FindMode.EverythingInSelf );
		return component.IsValid() ? PartTitle( component ) : CircuitNames.Of( go );
	}

	// Redeclare replaces every Chip port, even when the displayed values stay equal.
	public static CircuitPort FirstChipPort( CircuitComponent part )
	{
		if ( part is not CircuitChipComponent || !part.IsValid() ) return null;
		var ports = part.Ports;
		if ( ports.Inputs.Count > 0 ) return ports.Inputs[0];
		return ports.Outputs.Count > 0 ? ports.Outputs[0] : null;
	}

	public static Label AddFrequency( Panel parent, string value )
	{
		var row = parent.AddChild<Panel>( "pulse-frequency" );
		CircuitSheetPhrase.Set( row.AddChild<Label>( "pulse-frequency-title" ), "#circuit.sheet.effective_frequency" );
		var reading = row.AddChild<Label>( "pulse-frequency-value" );
		reading.Text = value ?? "—";
		return reading;
	}

	public static void MotionHeading( Panel sheet, string id )
	{
		var title = CircuitMotionGroups.Heading( id );
		if ( title is null ) return;
		var heading = sheet.AddChild<Label>( "circuit-section" );
		heading.AddClass( "motion-group" );
		heading.Text = title;
	}

	/// <summary>
	/// Select the actual port's half of Describe. A one-sided or partial line can
	/// identify a port by name only when the other direction has no such port.
	/// </summary>
	public static string ValueFor( string readout, CircuitPort port, CircuitPorts ports )
	{
		if ( port is null || ports is null || string.IsNullOrEmpty( readout ) ) return null;
		var input = ports.FindInput( port.Id );
		var output = ports.FindOutput( port.Id );
		if ( (port.IsInput ? input : output) != port ) return null;
		var arrow = Separator( readout );
		if ( arrow == -1 )
			return input is not null && output is not null ? null : ValueOf( readout, port.Id );
		if ( arrow < 0 ) return null;
		var side = port.IsInput ? readout.Substring( 0, arrow ).TrimEnd() : readout.Substring( arrow + 1 );
		return ValueOf( side, port.Id );
	}

	// CircuitValue wraps text without escaping embedded quotes. A closing
	// quote must end the value, not just be the next quote in the message.
	static int TextEnd( string text, int opening )
	{
		for ( var i = text.IndexOf( '"', opening + 1 ); i >= 0; i = text.IndexOf( '"', i + 1 ) )
		{
			if ( i + 1 == text.Length ) return i;
			if ( text[i + 1] != ',' && !(i + 2 < text.Length && text[i + 1] == ' ' && text[i + 2] == '→') ) continue;
			// A measurement like 5", wide still belongs to the message.
			var nextQuote = text.IndexOf( '"', i + 1 );
			var assign = text.IndexOf( " = ", i + 1, StringComparison.Ordinal );
			if ( nextQuote < 0 || (assign >= 0 && assign < nextQuote) ) return i;
		}
		return -1;
	}

	// Only a quote at the start of a value opens a text field.
	static int Separator( string text )
	{
		var arrow = -1;
		var start = 0;
		while ( start < text.Length )
		{
			var next = text.IndexOf( '→', start );
			if ( next < 0 ) break;
			var quote = text.IndexOf( " = \"", start, StringComparison.Ordinal );
			if ( quote >= 0 && quote < next )
			{
				var close = TextEnd( text, quote + 3 );
				if ( close < 0 ) return -2;
				start = close + 1;
				continue;
			}
			if ( arrow >= 0 ) return -2;
			arrow = next;
			start = next + 1;
		}
		return arrow;
	}

	/// <summary>Legacy name-only lookup. Without port metadata the first match wins.</summary>
	public static string ValueOf( string readout, string portId )
	{
		if ( string.IsNullOrEmpty( readout ) || string.IsNullOrEmpty( portId ) ) return null;
		var bar = readout.IndexOf( '|' );
		var start = bar >= 0 && bar < readout.IndexOf( " = ", StringComparison.Ordinal ) ? bar + 1 : 0;
		while ( start < readout.Length )
		{
			var at = readout.IndexOf( " = ", start, StringComparison.Ordinal );
			if ( at < 0 ) return null;
			var value = at + 3;
			if ( value >= readout.Length ) return null;
			// Skip the whole value even for a different port. Vectors, angles and
			// quoted text can contain commas, and text can contain arrows or bars.
			var first = readout[value];
			var end = value;
			if ( first == '[' || first == '(' || first == '"' )
			{
				end = first == '"' ? TextEnd( readout, value ) : readout.IndexOf( first == '[' ? ']' : ')', value + 1 );
				if ( end < 0 ) return null;
				end++;
			}
			var comma = readout.IndexOf( ',', end );
			var arrow = readout.IndexOf( '→', end );
			end = comma < 0 ? readout.Length : comma;
			if ( arrow >= 0 && arrow < end ) end = arrow;
			if ( string.Equals( readout.Substring( start, at - start ).Trim(), portId, StringComparison.OrdinalIgnoreCase ) )
			{
				var result = readout.Substring( value, end - value ).Trim();
				return result.Length == 0 || result.EndsWith( "…" ) ? null : result;
			}
			start = end + 1;
		}
		return null;
	}
}

/// <summary>
/// Scripts can't write to the clipboard, so this shows the text in a read-only field, selected, for the
/// player to copy with Ctrl+C.
/// </summary>
public sealed class CircuitCopyField : Panel
{
	TextEntry entry;
	string offered;
	bool selecting;

	public void Offer( string text )
	{
		if ( entry is null )
		{
			entry = AddChild<TextEntry>( "copy-text" );
			entry.Multiline = true;
			entry.ReadOnly = true;
			CircuitSheetPhrase.Set( AddChild<Label>( "copy-hint" ), "#circuit.wire.copy_hint" );
		}

		offered = text;
		entry.Text = text;
		AddClass( "offering" );
		entry.Focus();
		selecting = true;
	}

	public override void Tick()
	{
		base.Tick();
		// The selection only takes once the field has been laid out and has focus.
		if ( !selecting || !entry.HasFocus ) return;
		entry.SelectAllInChildren();
		selecting = entry.GetClipboardValue( false ) != offered;
	}
}

/// <summary>What one element of the sheet does, as data: see the sheet's OnEvent.</summary>
public sealed class CircuitWireCommand
{
	public Panel On { get; set; }
	public string Event { get; set; } = "onclick";
	/// <summary>The click goes no further than this element.</summary>
	public bool Stop { get; set; }
	public string Act { get; set; }
	public int Version { get; set; }
	public int Index { get; set; }
	public float Size { get; set; }
	public bool Flag { get; set; }
	public string Name { get; set; }
	public string Input { get; set; }
	public string Snapshot { get; set; }
	public Guid SourceId { get; set; }
	public Guid TargetId { get; set; }
	public CircuitComponent Part { get; set; }
	public CircuitComponent Peer { get; set; }
	public CircuitPort Port { get; set; }
	public CircuitBatch Row { get; set; }
	public TextEntry Entry { get; set; }
	public Label Id { get; set; }
	public CircuitCopyField Offer { get; set; }
}
