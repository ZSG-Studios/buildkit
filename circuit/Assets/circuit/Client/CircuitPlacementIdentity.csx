using Sandbox.UI;

/// <summary>The name belongs to the placement draft. Only a placed object has a UUID.</summary>
public sealed class CircuitPlacementIdentity : CircuitClickPanel
{
	CircuitTextValue value;
	TextEntry entry;
	string observed;

	public static CircuitPlacementIdentity Add( Panel parent, CircuitTextValue name )
	{
		var panel = parent.AddChild<CircuitPlacementIdentity>( "placement-identity" );
		panel.Bind( name );
		return panel;
	}

	void Bind( CircuitTextValue name )
	{
		value = name;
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
		entry.Text = observed = value.Read() ?? "";
		On( entry, new CircuitClick { Act = "change", Event = "onchange" } );
		On( entry, new CircuitClick { Act = "commit", Event = "onsubmit" } );
		On( entry, new CircuitClick { Act = "commit", Event = "onblur" } );
		var clear = line.AddChild<Panel>( "placement-clear" );
		clear.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.wire.clear_label" );
		clear.AddChild<IconPanel>().Text = "clear";
		On( clear, new CircuitClick { Act = "clear", Stop = true } );
	}

	protected override void Run( CircuitClick click )
	{
		if ( click.Act == "change" ) Commit( false );
		else if ( click.Act == "commit" ) Commit( true );
		else if ( click.Act == "clear" )
		{
			if ( !this.IsValid() || !entry.IsValid() ) return;
			entry.Text = "";
			Commit( true );
		}
		else if ( click.Act == "ports" ) TogglePorts( click );
	}

	void Commit( bool normalize )
	{
		if ( !this.IsValid() || !entry.IsValid() || (value.Read() ?? "") != observed ) return;
		var clean = CircuitComponent.CleanLabel( entry.Text );
		if ( observed != clean ) value.Write( clean );
		observed = value.Read() ?? "";
		if ( normalize && entry.Text != observed ) entry.Text = observed;
	}

	public override void Tick()
	{
		base.Tick();
		if ( !entry.IsValid() ) return;
		var current = value.Read() ?? "";
		if ( current != observed ) entry.Text = observed = current;
	}

	// Only inspect built-ins on demand. No extension callbacks or active preview entities.
	public static void Ports( CircuitPlacementIdentity box, CircuitCatalogEntry catalog )
	{
		if ( catalog is null || catalog.IsExtension ) return;
		var button = box.AddChild<Panel>( "placement-ports" );
		button.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.placement.ports_hint" );
		var icon = button.AddChild<IconPanel>();
		icon.Text = "expand_more";
		CircuitSheetPhrase.Set( button.AddChild<Label>(), "#circuit.placement.ports" );
		box.On( button, new CircuitClick { Act = "ports", Stop = true, Entry = catalog, Icon = icon } );
	}

	void TogglePorts( CircuitClick click )
	{
		var catalog = click.Entry;
		if ( CircuitCatalog.IsExcluded( catalog.Id ) ) return;
		// The list stays with the button's click once it is shown.
		if ( click.Other.IsValid() )
		{
			click.Other.Delete( true );
			click.Other = null;
			click.Icon.Text = "expand_more";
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
				string.Join( "\n", layout.Inputs.Select( p => p.Id + " Â· " + p.Type ) ) );
			if ( layout.Outputs.Count > 0 ) lines.Add( CircuitSheetPhrase.Resolve( "#circuit.placement.outputs" ) + "\n" +
				string.Join( "\n", layout.Outputs.Select( p => p.Id + " Â· " + p.Type ) ) );
			var summary = AddChild<Label>( "placement-summary" );
			summary.Text = string.Join( "\n\n", lines );
			click.Other = summary;
			click.Icon.Text = "expand_less";
		}
		finally { root.DestroyImmediate(); }
	}
}

/// <summary>A name a box shows and changes, as an object rather than callbacks.</summary>
public class CircuitTextValue
{
	public virtual string Read() => "";
	public virtual void Write( string text ) { }
}

/// <summary>The name in a placement draft, for as long as it still places the same part.</summary>
public sealed class CircuitPlacerName : CircuitTextValue
{
	public CircuitPlacer Place { get; set; }
	public string Entry { get; set; }
	public override string Read() => Place.PlacementLabel;
	public override void Write( string text )
	{
		if ( Place.Entry == Entry && !Place.Editing && !Place.Linking ) Place.PlacementLabel = text;
	}
}

public sealed class CircuitChipName : CircuitTextValue
{
	public CircuitChipTool Tool { get; set; }
	public override string Read() => Tool.PlacementLabel;
	public override void Write( string text ) => Tool.PlacementLabel = text;
}

public sealed class CircuitDoorName : CircuitTextValue
{
	public CircuitDoorTool Tool { get; set; }
	public override string Read() => Tool.PlacementLabel;
	public override void Write( string text ) => Tool.PlacementLabel = text;
}
