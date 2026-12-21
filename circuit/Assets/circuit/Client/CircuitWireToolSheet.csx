using Sandbox.UI;

/// <summary>
/// Live ports for the followed or pinned part, with a separate edit action per connection.
/// Changes to a reading refresh the existing label without interrupting interaction.
/// </summary>
public sealed class CircuitWireToolSheet : Panel
{
	static readonly string[] Modes = new string[]
	{
		"#circuit.wire.combine0", "#circuit.wire.combine1", "#circuit.wire.combine2",
		"#circuit.wire.combine3", "#circuit.wire.combine4", "#circuit.wire.combine5"
	};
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
	readonly Dictionary<CircuitComponent, string> shownLabels = new();
	CircuitComponent labelPart;
	TextEntry labelEntry;
	string expectedLabel;
	readonly Dictionary<CircuitPort, Label> readings = new();
	Label frequency;
	string lastReading;
	string shownKey;
	CircuitPort chipPort;
	int generation;

	/// <summary>
	/// Makes the pane for <paramref name="tool"/>.
	/// </summary>
	public CircuitWireToolSheet( CircuitWireTool tool )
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
					}
					.wire-reading, .wire-pin-title { color: $ui-text-strong; font-weight: 600; }
					.wire-pin-title { margin-left: auto; }
				}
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
		Rebuild();
	}

	/// <summary>
	/// Rebuilds the rows when the aimed part, its wire ends or the step changed.
	/// </summary>
	public override void Tick()
	{
		base.Tick();

		var key = Key();
		if ( key != shownKey || chipPort != FirstChipPort( tool.SheetPart ) || PeersChanged() ) Rebuild();
		else UpdateReadings();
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
			var value = string.IsNullOrEmpty( lastReading ) ? pair.Key.Value?.ToString() : ValueFor( lastReading, pair.Key, ports );
			if ( pair.Value.Text != (value ?? "—") ) pair.Value.Text = value ?? "—";
		}
	}

	string Key()
	{
		var part = tool.SheetPart;
		var batch = tool.Batch;
		var current = "";
		if ( tool.Matching )
		{
			var dynamicLayout = batch.Source is CircuitSelector || batch.Source is CircuitMultiGate;
			foreach ( var row in batch.Rows() )
			{
				var target = row.Target;
				current += target.IsValid() ? CircuitCableView.Snapshot( target ) + "/" + target.WiredInputs + "/" + target.WireModes + ";" : "missing;";
				if ( dynamicLayout || target is CircuitSelector || target is CircuitMultiGate )
					current += row.Current() ? "current;" : "stale;";
			}
		}
		var draft = tool.Editing ? $"{tool.EditFrom?.Id}:{tool.EditOutput}:{tool.EditTo?.Id}:{tool.EditInput}:{tool.PickingEndpoint}:{tool.PickingSource}" : "";
		var layout = part is CircuitMultiGate gate ? gate.Slots : part is CircuitSelector selector ? selector.Binding : 0;
		var watch = $"{tool.Active}:{layout}:{tool.FollowAim}:{tool.Pinned?.Id}:{tool.Aimed?.Id}:{part?.Id}:{part?.WireRevision}:{part?.WireEnds}:{part?.WireModes}:{part?.WiredInputs}";
		var pick = $"{tool.Connecting}:{tool.PendingPart?.Id}:{tool.PendingPart?.WireModes}:{tool.PendingPort?.Id}:{tool.PendingPort?.IsInput}:{tool.UnwireReady}:{tool.MultipleWires}";
		return $"{watch}:{pick}:{draft}:{batch.Source.IsValid()}:{batch.Target.IsValid()}:{current}:{tool.Advanced}:{tool.Combine}:{tool.DraftPaint}:{tool.PortNames}:{tool.VisibleCable}:{tool.CableWidth}:{tool.SnapRoute}:{tool.Bends}:{tool.MovingBend}:{tool.Editing}:{tool.Matching}:{batch.Revision}";
	}

	void Rebuild()
	{
		generation++;
		shownKey = Key();
		SetClass( "wire-batch", tool.Matching );
		chipPort = FirstChipPort( tool.SheetPart );
		SetClass( "motion-sheet", !tool.Matching && tool.SheetPart is CircuitGps && tool.SheetPart.IsValid() );
		readings.Clear();
		peers.Clear();
		revisions.Clear();
		peerEnds.Clear();
		peerModes.Clear();
		shownLabels.Clear();
		var draftLabel = labelPart.IsValid() && labelPart == tool.SheetPart && expectedLabel == labelPart.WireLabel
			? labelEntry?.Text : null;
		labelEntry = null;
		labelPart = null;
		frequency = null;
		lastReading = null;
		DeleteChildren( true );

		if ( tool.Editing ) EditControls();
		else
		{
			var match = AddChild<Panel>( "wire-names" );
			match.AddChild<IconPanel>().Text = tool.Matching ? "check_box" : "check_box_outline_blank";
			CircuitSheetPhrase.Set( match.AddChild<Label>(), "#circuit.batch.match" );
			match.AddEventListener( "onclick", () => { tool.CancelWire(); tool.Matching = !tool.Matching; } );
		}
		PaintControls();
		if ( tool.Matching ) { BatchControls(); return; }
		if ( !tool.Editing ) CombineControls();
		StyleControls();
		if ( !tool.Editing ) Steps();
		AimedPart( draftLabel );
		UpdateReadings();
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
		if ( !missing ) BatchAction( actions, "batch-refresh", "refresh", "#circuit.batch.refresh", () =>
		{
			if ( batch.Revision == revision ) batch.RefreshTargets( false );
		} );
		BatchAction( actions, "batch-clear", "clear_all", "#circuit.batch.clear", () =>
		{
			if ( batch.Revision == revision ) batch.ClearTargets();
		} );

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
			BatchAction( this, "batch-replace", "swap_horiz", "#circuit.batch.replace", () =>
			{
				if ( batch.Revision == revision && batch.AllCurrent() ) batch.RefreshTargets( true );
			} );
			BatchAction( this, "batch-keep", "lock", "#circuit.batch.keep", () =>
			{
				if ( batch.Revision == revision && batch.AllCurrent() ) batch.RefreshTargets( false );
			} );
		}
		var total = batch.TotalSelected();
		if ( total < 1 || total > CircuitBatch.InputLimit ) return;
		var apply = AddChild<Panel>( "wire-names" );
		apply.AddClass( "batch-apply" );
		BatchRow( apply );
		CircuitSheetPhrase.Set( apply.AddChild<Label>(), "#circuit.batch.apply" );
		apply.AddChild<Label>().Text = $"{total}/{CircuitBatch.InputLimit}";
		apply.AddEventListener( "onclick", () =>
		{
			if ( batch.Revision == revision && batch.AllCurrent() ) tool.ApplyBatch();
		} );
	}

	void BatchAction( Panel parent, string style, string icon, string phrase, System.Action click )
	{
		var button = parent.AddChild<Panel>( "wire-choice" );
		BatchRow( button );
		button.AddClass( style );
		button.AddChild<IconPanel>().Text = icon;
		CircuitSheetPhrase.Set( button.AddChild<Label>(), phrase );
		button.AddEventListener( "onclick", () => click() );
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
		remove.AddEventListener( "onclick", () =>
		{
			if ( tool.Batch.Revision == revision ) tool.Batch.RemoveTarget( row );
		} );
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
					choice.AddEventListener( "onclick", () =>
					{
						if ( tool.Batch.Revision == revision && tool.Batch.AllCurrent() ) tool.ManualInputFor( row, id );
					} );
				}
				else choice.AddClass( "wire-unavailable" );
			}
			else
			{
				var selected = row.Selected.Contains( id );
				choice.SetClass( "wire-selected", selected );
				choice.AddChild<IconPanel>().Text = selected ? "check_box" : "check_box_outline_blank";
				choice.AddChild<Label>().Text = port.Id + " → " + id;
				if ( target.IsWired( id ) )
				{
					occupied = true;
					CircuitSheetPhrase.Set( choice.AddChild<Label>(), selected ? "#circuit.batch.replacing" : "#circuit.batch.occupied" );
				}
				choice.AddEventListener( "onclick", () =>
				{
					if ( tool.Batch.Revision == revision ) row.Toggle( id );
				} );
			}
			if ( target.IsWired( id ) )
			{
				choice.AddClass( "batch-occupied" );
				WhereItGoes( choice, input, true );
			}
		}
		return occupied;
	}

	Panel ActionRow( string icon, string label, System.Action action )
	{
		var row = AddChild<Panel>( "wire-choice" );
		row.AddChild<IconPanel>().Text = icon;
		CircuitSheetPhrase.Set( row.AddChild<Label>(), label );
		row.AddEventListener( "onclick", () => action() );
		return row;
	}

	void EditControls()
	{
		var header = AddChild<Panel>( "wire-editing" );
		header.AddChild<Label>( "wire-edit-from" ).Text = EndpointText( tool.EditFrom, tool.EditOutput );
		header.AddChild<Label>( "wire-edit-to" ).Text = "→ " + EndpointText( tool.EditTo, tool.EditInput );
		var source = ActionRow( "logout", "#circuit.route.source", () => tool.PickEndpoint( true ) );
		source.AddClass( "wire-edit-source" );
		source.SetClass( "wire-selected", tool.PickingEndpoint && tool.PickingSource );
		var target = ActionRow( "login", "#circuit.route.destination", () => tool.PickEndpoint( false ) );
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
		if ( mode > 0 && mode < Modes.Length )
			CircuitSheetPhrase.Set( row.AddChild<Label>( "wire-mode" ), Modes[mode] );
	}

	void CombineControls()
	{
		var toggle = ActionRow( tool.Advanced ? "expand_less" : "expand_more", "#circuit.setting.advanced",
			() => tool.Advanced = !tool.Advanced );
		toggle.AddClass( "wire-advanced" );
		var mode = tool.Combine;
		if ( mode >= 0 && mode < Modes.Length )
			CircuitSheetPhrase.Set( toggle.AddChild<Label>( "wire-mode" ), Modes[mode] );
		if ( !tool.Advanced )
		{
			CircuitSheetPhrase.Set( toggle.AddChild<Label>(), "#circuit.wire.combine" );
			return;
		}

		CircuitSheetPhrase.Set( AddChild<Label>( "circuit-section" ), "#circuit.wire.combine" );
		var input = tool.PendingPort;
		var version = generation;
		var group = AddChild<Panel>( "wire-modes" );
		for ( int i = 0; i < Modes.Length; i++ )
		{
			var index = i;
			if ( i == CircuitCombine.Any || i == CircuitCombine.Sum )
			{
				group = AddChild<Panel>( "wire-modes" );
				var kind = i == CircuitCombine.Any ? CircuitType.Bool : CircuitType.Number;
				CircuitSheetPhrase.Set( group.AddChild<Label>( "wire-kind" ), CircuitTypes.Phrase( kind ) );
			}
			var choice = group.AddChild<Panel>( "wire-choice" );
			choice.AddClass( "wire-combine" );
			CircuitSheetPhrase.Set( choice.AddChild<Label>(), Modes[i] );
			choice.SetClass( "wire-selected", mode == i );
			if ( input is { IsInput: true } && !CircuitWireTool.AcceptsMode( tool.PendingPart, input, i ) )
			{
				choice.AddClass( "wire-unavailable" );
				continue;
			}
			choice.AddEventListener( "onclick", () =>
			{
				if ( Live( version ) && tool.Advanced && !tool.Editing && !tool.Matching ) tool.Combine = index;
			} );
		}
	}

	void StyleControls()
	{
		var cable = AddChild<Panel>( "wire-names" );
		cable.AddChild<IconPanel>().Text = tool.VisibleCable ? "check_box" : "check_box_outline_blank";
		CircuitSheetPhrase.Set( cable.AddChild<Label>(), "#circuit.setting.visible_cable" );
		cable.AddEventListener( "onclick", () => tool.VisibleCable = !tool.VisibleCable );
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
				choice.AddEventListener( "onclick", () => tool.CableWidth = size );
			}
		}
		var snap = AddChild<Panel>( "wire-names" );
		snap.AddChild<IconPanel>().Text = tool.SnapRoute ? "check_box" : "check_box_outline_blank";
		CircuitSheetPhrase.Set( snap.AddChild<Label>(), "#circuit.setting.snap_route" );
		snap.AddEventListener( "onclick", () => tool.SnapRoute = !tool.SnapRoute );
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
				move.AddEventListener( "onclick", () => tool.MoveBend( index ) );
				var drop = line.AddChild<IconPanel>( "wire-choice" );
				drop.Text = "delete";
				drop.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.route.remove" );
				drop.AddEventListener( "onclick", () => tool.RemoveBend( index ) );
			}
			if ( tool.Bends > 0 ) ActionRow( "undo", "#circuit.hint.undo_bend", () => tool.UndoBend() );
			if ( tool.Editing ) ActionRow( "done", "#circuit.route.save", () => tool.SaveRoute() ).AddClass( "wire-save" );
			ActionRow( "close", tool.Editing ? "#circuit.edit.cancel" : "#circuit.hint.wire_cancel", () => tool.CancelWire() ).AddClass( "wire-cancel" );
		}
		var names = AddChild<Panel>( "wire-names" );
		names.AddChild<IconPanel>( "wire-toggle" ).Text = tool.PortNames ? "check_box" : "check_box_outline_blank";
		names.AddChild<Label>().Text = "#circuit.setting.port_names";
		names.AddEventListener( "onclick", e =>
		{
			tool.PortNames = !tool.PortNames;
			e.StopPropagation();
		} );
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
		pigment.Style.BackgroundColor = CircuitRoute.Colour( index );
		pigment.Style.FlexGrow = 1;
		pigment.Style.AlignItems = Align.Center;
		pigment.Style.JustifyContent = Justify.Center;
		pigment.Style.PointerEvents = PointerEvents.None;
		var check = pigment.AddChild<IconPanel>( "wire-check" );
		check.Text = "check";
		check.Style.Opacity = selected ? 1f : 0f;
		check.Style.PointerEvents = PointerEvents.None;
		option.AddEventListener( "onclick", e =>
		{
			tool.DraftPaint = index;
			e.StopPropagation();
		} );
	}

	void Steps()
	{
		var title = AddChild<Panel>( "wire-line" );
		title.AddChild<Label>( "circuit-section" ).Text = "#circuit.sheet.wiring";
		AddStep( 1, "#circuit.sheet.step_pick", !tool.Connecting );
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
			() => tool.FollowAim = !tool.FollowAim );
		follow.AddClass( "wire-follow" );
		var aimed = tool.Aimed;
		var pinned = tool.Pinned;
		if ( aimed.IsValid() || pinned.IsValid() )
		{
			var unpin = pinned.IsValid() && (!tool.FollowAim || !aimed.IsValid() || aimed == pinned);
			var pin = ActionRow( "push_pin", unpin ? "#circuit.hint.unpin" : "#circuit.hint.pin", () =>
			{
				if ( tool.Aimed != aimed || tool.Pinned != pinned ) return;
				if ( unpin ) tool.Unpin();
				else tool.TogglePin();
			} );
			pin.AddClass( "wire-pin" );
			pin.SetClass( "wire-selected", unpin );
			pin.AddChild<Label>( "wire-pin-title" ).Text = PartTitle( unpin ? pinned : aimed );
		}
		var part = tool.SheetPart;
		AddChild<Label>( "circuit-section" ).Text = part.IsValid() ? PartTitle( part ) : "#circuit.sheet.no_part";
		if ( !part.IsValid() ) return;

		Identity( part, draftLabel );
		if ( part is CircuitPulseGate ) frequency = AddFrequency( this, null );
		Ports( part, part.Ports.Inputs, true );
		Ports( part, part.Ports.Outputs, false );
	}

	void Identity( CircuitComponent part, string draftLabel )
	{
		var version = generation;
		var expected = part.WireLabel;
		labelPart = part;
		expectedLabel = expected;
		var box = AddChild<Panel>( "wire-identity" );
		CircuitSheetPhrase.Set( box.AddChild<Label>( "wire-caption" ), "#circuit.wire.label" );
		var entry = box.AddChild<TextEntry>( "wire-label" );
		labelEntry = entry;
		entry.MaxLength = 48;
		entry.Placeholder = CircuitSheetPhrase.Resolve( "#circuit.wire.label_hint" );
		entry.Text = draftLabel ?? expected ?? "";
		var actions = box.AddChild<Panel>( "wire-label-actions" );
		var save = actions.AddChild<Panel>( "wire-choice" );
		save.AddChild<IconPanel>().Text = "save";
		CircuitSheetPhrase.Set( save.AddChild<Label>(), "#circuit.wire.rename" );
		var clear = actions.AddChild<Panel>( "wire-choice" );
		clear.AddChild<IconPanel>().Text = "clear";
		CircuitSheetPhrase.Set( clear.AddChild<Label>(), "#circuit.wire.clear_label" );
		save.AddEventListener( "onclick", () => SubmitLabel( version, part, expected, entry, false ) );
		clear.AddEventListener( "onclick", () => SubmitLabel( version, part, expected, entry, true ) );
		entry.AddEventListener( "onsubmit", () => SubmitLabel( version, part, expected, entry, false ) );
		entry.AddEventListener( "onescape", () => { entry.Text = expected ?? ""; entry.Blur(); } );

		var copy = box.AddChild<Panel>( "wire-uuid-copy" );
		CircuitSheetPhrase.Set( copy.AddChild<Label>(), "#circuit.wire.uuid" );
		copy.AddChild<IconPanel>().Text = "content_copy";
		var id = box.AddChild<Label>( "wire-uuid" );
		id.Selectable = true;
		id.Text = part.WireUUID;
		copy.AddEventListener( "onclick", () =>
		{
			if ( Live( version ) && part.IsValid() && tool.SheetPart == part && part.WireUUID == id.Text )
				Clipboard.SetText( part.WireUUID );
		} );
	}

	void SubmitLabel( int version, CircuitComponent part, string expected, TextEntry entry, bool clear )
	{
		if ( !Live( version ) || !part.IsValid() || part.GameObject.IsDestroyed || tool.SheetPart != part ) return;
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

			row.AddChild<Label>( "circuit-port-name" ).Text = port.Id;
			row.AddChild<Label>( "circuit-port-kind" ).Text = CircuitTypes.Phrase( port.Type );
			if ( inputs ) ShowMode( row, part.InputMode( port.Id ) );
			var reading = row.AddChild<Label>( "wire-reading" );
			reading.Tokenize = false;
			if ( motion && (port.Type == CircuitType.Vector || port.Type == CircuitType.Angle) ) reading.AddClass( "motion-reading" );
			reading.Text = "—";
			readings[port] = reading;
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
		for ( int i = 1; i < Modes.Length; i++ )
		{
			if ( !CircuitCombine.Valid( i, port ) || (current != 0 && current != i) ) continue;
			if ( group is null )
			{
				if ( current == CircuitCombine.Single && tool.Combine == CircuitCombine.Single )
				{
					var warning = row.AddChild<Label>( "wire-replace-warning" );
					CircuitSheetPhrase.Set( warning, "#circuit.wire.single_replace" );
					warning.AddEventListener( "onclick", e => e.StopPropagation() );
				}
				if ( tool.Advanced ) return;
				group = row.AddChild<Panel>( "wire-modes" );
				group.AddEventListener( "onclick", e => e.StopPropagation() );
				CircuitSheetPhrase.Set( group.AddChild<Label>( "wire-kind" ), "#circuit.wire.combine" );
			}
			var mode = i;
			var choice = group.AddChild<Panel>( "wire-choice" );
			choice.AddClass( "wire-input-mode" );
			choice.SetClass( "wire-selected", mode == tool.Combine );
			CircuitSheetPhrase.Set( choice.AddChild<Label>(), Modes[mode] );
			choice.AddEventListener( "onclick", e =>
			{
				e.StopPropagation();
				if ( !Live( version ) || tool.SheetPart != part || !part.IsValid() || tool.Editing || tool.Matching ||
					part.Ports.FindInput( port.Id ) != port || !CircuitWireTool.AcceptsMode( part, port, mode ) ) return;
				// Selecting a mode never sends a link or changes the pending port.
				tool.Combine = mode;
			} );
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
			row.AddChild<IconPanel>( "wire-compat" ).Text = pending || current ? "check_circle" : "add_circle_outline";
		var version = generation;
		row.AddEventListener( "onclick", e =>
		{
			e.StopPropagation();
			if ( !Live( version ) || !part.IsValid() || !part.Active || part.GameObject.IsDestroyed || part != tool.SheetPart ) return;
			var actual = port.IsInput ? part.Ports.FindInput( port.Id ) : part.Ports.FindOutput( port.Id );
			if ( actual != port || tool.Matching || (tool.Editing && !tool.PickingEndpoint) ) return;
			tool.SelectPort( part, port );
		} );
	}

	// One label per end: the other part's name phrase and a plain "/port" after it, so the
	// phrase still resolves while the port id reads as text.
	void WhereItGoes( Panel row, CircuitPort port, bool inputs, CircuitComponent part = null )
	{
		var wired = false;
		for ( var i = 0; i < ends.Count; i++ )
		{
			var end = ends[i];
			if ( !string.Equals( end.Port, port.Id, StringComparison.OrdinalIgnoreCase ) ) continue;
			wired = true;
			var line = part is null ? row : row.AddChild<Panel>( "wire-endpoint" );
			line.AddChild<Label>( "circuit-port-arrow" ).Text = inputs ? "←" : "→";
			line.AddChild<Label>( "circuit-end-part" ).Text = EndPartTitle( end.OtherId );
			line.AddChild<Label>( "circuit-end-port" ).Text = "/" + end.OtherPort;
			if ( part is null || !Guid.TryParse( end.OtherId, out var guid ) ) continue;
			var peer = Peer( guid );
			peers[guid] = peer;
			revisions[guid] = peer?.WireRevision ?? -1;
			peerEnds[guid] = peer?.WireEnds;
			peerModes[guid] = peer?.WireModes;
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
				peer?.WireModes != peerModes[pair.Key] ) return true;
		}
		return false;
	}

	void LinkActions( Panel line, CircuitComponent source, string output, CircuitComponent target, string input, bool incoming )
	{
		if ( !target.IsWired( input ) ) return;
		// A remote destination may replicate later than its source. Never guess which
		// sibling to edit or open a replacement wire from an outdated fan-out row.
		CircuitWireEnds.Parse( target.WireEnds, true, reverse );
		var id = source.GameObject.Id;
		var targetId = target.GameObject.Id;
		if ( Peer( id ) != source || Peer( targetId ) != target ) return;
		var matches = 0;
		foreach ( var link in reverse )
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
		edit.AddEventListener( "onclick", e =>
		{
			e.StopPropagation();
			if ( Live( version ) && Peer( id ) == source && Peer( targetId ) == target &&
				tool.SheetPart == (incoming ? target : source) && CircuitCableView.Snapshot( target ) == snapshot )
				tool.EditRoute( target, input, snapshot, source, output );
		} );
		remove.AddEventListener( "onclick", e =>
		{
			e.StopPropagation();
			if ( Live( version ) && Peer( id ) == source && Peer( targetId ) == target &&
				tool.SheetPart == (incoming ? target : source) && CircuitCableView.Snapshot( target ) == snapshot )
				tool.Disconnect( target, input, snapshot, source, output );
		} );
	}

	string PartTitle( CircuitComponent part )
	{
		var entry = CircuitCatalog.Find( part.CatalogId );
		var title = entry is not null ? CircuitSheetPhrase.Resolve( entry.Title ) : part.GameObject.Name;
		shownLabels[part] = part.WireLabel;
		return string.IsNullOrEmpty( part.WireLabel ) ? title : title + " · " + part.WireLabel;
	}

	string EndPartTitle( string objectId )
	{
		if ( !Guid.TryParse( objectId, out var id ) ) return "?";

		var go = CircuitWireRegistry.Find( id );
		if ( go is null || go.IsDestroyed ) return "?";

		var component = go.Components.Get<CircuitComponent>( FindMode.EverythingInSelf );
		return component.IsValid() ? PartTitle( component ) : go.Name;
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
