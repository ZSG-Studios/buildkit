using Sandbox.UI;

/// <summary>The name belongs to the placement draft. Only a placed object has a UUID.</summary>
public sealed class CircuitPlacementIdentity : Panel
{
	Func<string> read;
	Action<string> write;
	TextEntry entry;
	string observed;

	public static Panel Add( Panel parent, Func<string> read, Action<string> write )
	{
		var panel = parent.AddChild<CircuitPlacementIdentity>( "placement-identity" );
		panel.Bind( read, write );
		return panel;
	}

	void Bind( Func<string> source, Action<string> change )
	{
		read = source;
		write = change;
		StyleSheet.Parse( @"
			@import ""/UI/Theme.scss"";
			@mixin component-theme {
				.placement-identity {
					flex-direction: column;
					width: 100%;
					min-width: 0;
					flex-shrink: 0;
					gap: 8px;
					padding: 8px;
					border-radius: $ui-menu-radius;
					background-color: $ui-well;
					color: $ui-text;
					font-size: $ui-settings-font;
					.placement-head, .placement-line, .placement-ports {
						width: 100%;
						align-items: center;
						gap: 8px;
						flex-shrink: 0;
					}
					.placement-head { flex-wrap: wrap; justify-content: space-between; }
					.placement-caption { color: $ui-text-strong; font-weight: 600; }
					.placement-uuid, .placement-summary { white-space: normal; color: $ui-text-label; max-width: 100%; }
					.placement-summary { flex-shrink: 0; width: 100%; }
					.placement-label {
						@include ui-text-entry;
						min-width: 0;
						flex-grow: 1;
						flex-basis: 0;
						height: $ui-menu-control-height;
						pointer-events: all;
					}
					.placement-clear, .placement-ports {
						pointer-events: all;
						cursor: pointer;
						border-radius: $ui-menu-radius;
						min-height: $ui-menu-control-height;
						align-items: center;
						&:hover { background-color: $ui-hover-fill; }
					}
					.placement-clear { flex-shrink: 0; width: $ui-menu-control-height; justify-content: center; }
					.placement-ports { padding: 6px 8px; label { min-width: 0; white-space: normal; } }
				}
			}
			@import ""/UI/Theme/Apply.scss"";
		", true );
		var header = AddChild<Panel>( "placement-head" );
		header.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.placement.identity_hint" );
		CircuitSheetPhrase.Set( header.AddChild<Label>( "placement-caption" ), "#circuit.wire.label" );
		CircuitSheetPhrase.Set( header.AddChild<Label>( "placement-uuid" ), "#circuit.placement.uuid" );
		var line = AddChild<Panel>( "placement-line" );
		entry = line.AddChild<TextEntry>( "placement-label" );
		entry.MaxLength = 48;
		entry.Placeholder = CircuitSheetPhrase.Resolve( "#circuit.wire.label_hint" );
		entry.Tooltip = header.Tooltip;
		entry.Text = observed = read() ?? "";
		entry.AddEventListener( "onchange", () => Commit( false ) );
		entry.AddEventListener( "onsubmit", () => Commit( true ) );
		entry.AddEventListener( "onblur", () => Commit( true ) );
		var clear = line.AddChild<Panel>( "placement-clear" );
		clear.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.wire.clear_label" );
		clear.AddChild<IconPanel>().Text = "clear";
		clear.AddEventListener( "onclick", e =>
		{
			e.StopPropagation();
			if ( !this.IsValid() || !entry.IsValid() ) return;
			entry.Text = "";
			Commit( true );
		} );
	}

	void Commit( bool normalize )
	{
		if ( !this.IsValid() || !entry.IsValid() || (read() ?? "") != observed ) return;
		var clean = CircuitComponent.CleanLabel( entry.Text );
		if ( observed != clean ) write( clean );
		observed = read() ?? "";
		if ( normalize && entry.Text != observed ) entry.Text = observed;
	}

	public override void Tick()
	{
		base.Tick();
		if ( !entry.IsValid() ) return;
		var current = read() ?? "";
		if ( current != observed ) entry.Text = observed = current;
	}

	// Only inspect built-ins on demand. No extension callbacks or active preview entities.
	public static void Ports( Panel box, CircuitCatalogEntry catalog )
	{
		if ( catalog is null || catalog.IsExtension ) return;
		var button = box.AddChild<Panel>( "placement-ports" );
		button.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.placement.ports_hint" );
		var icon = button.AddChild<IconPanel>();
		icon.Text = "expand_more";
		CircuitSheetPhrase.Set( button.AddChild<Label>(), "#circuit.placement.ports" );
		Panel body = null;
		button.AddEventListener( "onclick", e =>
		{
			e.StopPropagation();
			if ( !button.IsValid() || CircuitCatalog.IsExcluded( catalog.Id ) ) return;
			if ( body.IsValid() )
			{
				body.Delete( true );
				body = null;
				icon.Text = "expand_more";
				return;
			}
			var root = new GameObject( false, "Circuit placement ports" );
			try
			{
				root.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
				root.NetworkMode = NetworkMode.Never;
				var part = catalog.Create( root );
				if ( !part.IsValid() ) return;
				part.CatalogId = catalog.Id;
				var layout = part.Ports;
				var lines = new List<string>();
				if ( layout.Inputs.Count > 0 ) lines.Add( CircuitSheetPhrase.Resolve( "#circuit.placement.inputs" ) + "\n" +
					string.Join( "\n", layout.Inputs.Select( p => p.Id + " · " + p.Type ) ) );
				if ( layout.Outputs.Count > 0 ) lines.Add( CircuitSheetPhrase.Resolve( "#circuit.placement.outputs" ) + "\n" +
					string.Join( "\n", layout.Outputs.Select( p => p.Id + " · " + p.Type ) ) );
				var summary = box.AddChild<Label>( "placement-summary" );
				summary.Text = string.Join( "\n\n", lines );
				body = summary;
				icon.Text = "expand_less";
			}
			finally { root.DestroyImmediate(); }
		} );
	}
}
