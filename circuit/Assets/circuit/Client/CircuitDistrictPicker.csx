using Sandbox.UI;

/// <summary>District numbers are shared by the placement tools and their authored models.</summary>
public static class CircuitDistrictPicker
{
	public static Panel Add( Panel parent, Func<int> read, Action<int> write, Func<int, string> thumbnail = null )
	{
		var picker = parent.AddChild<CircuitChoicePicker>( "circuit-district" );
		picker.Setup( "#circuit.setting.model_style", 4, read, write, index => Name( index ), thumbnail );
		return picker;
	}

	static string Name( int index )
	{
		switch ( index )
		{
			case 0: return "#circuit.model.industrial";
			case 1: return "#circuit.model.residential";
			case 2: return "#circuit.model.commercial";
			case 3: return "#circuit.model.underground";
			default: return "#circuit.setting.choose";
		}
	}
}

/// <summary>One compact native list. Only build its thumbnails while expanded.</summary>
public sealed class CircuitChoicePicker : Panel
{
	Func<int> read;
	Action<int> write;
	Func<int, string> name;
	Func<int, string> thumbnail;
	int count;
	int selected;
	Panel options;
	Label current;
	IconPanel arrow;
	CircuitSoundEmitterDraft speaker;
	IconPanel listen;
	SoundHandle sample;
	double stopAt;
	bool retired;

	public CircuitChoicePicker()
	{
		AddClass( "circuit-picker" );
		StyleSheet.Parse( @"
			@import ""/UI/Theme.scss"";
			@mixin component-theme
			{
				.circuit-picker {
					width: 100%;
					flex-direction: column;
					flex-shrink: 0;
					gap: $hud-radius-sm;
					color: $ui-text;
					font-size: $ui-settings-font;
					.choice-heading { @include ui-section-header; }
					.choice-line { flex-direction: row; width: 100%; min-width: 0; flex-shrink: 0; gap: $hud-radius-sm; }
					.choice-toggle, .choice-option, .sound-preview {
						@include ui-sidebar-row;
						background-color: $ui-input-bg;
						color: $ui-text-strong;
						align-items: center;
						min-height: $ui-menu-control-height;
						min-width: 0;
						flex-shrink: 0;
						gap: $hud-radius-sm;
						padding: $hud-radius-sm $hud-radius;
						pointer-events: all;
						cursor: pointer;
						&:hover { background-color: $ui-blue-soft; }
						&.selected { @include ui-selected( $ui-catalog-selected-bg ); }
					}
					.choice-toggle { flex-grow: 1; flex-basis: 0; }
					.sound-preview {
						width: $ui-menu-control-height;
						min-width: $ui-menu-control-height;
						padding: 0;
						justify-content: center;
					}
					.choice-current, .choice-name { flex-grow: 1; min-width: 0; white-space: normal; }
					.choice-options {
						flex-direction: column;
						gap: $hud-radius-sm;
						flex-shrink: 0;
					}
					.choice-thumb { width: 36px; height: 36px; flex-shrink: 0; }
					.choice-check { opacity: 0; }
					.selected .choice-check { opacity: 1; }
					.choice-icon, .choice-check { flex-shrink: 0; pointer-events: none; }
				}
			}
			@import ""/UI/Theme/Apply.scss"";", true );
	}

	public void Setup( string title, int total, Func<int> get, Action<int> set, Func<int, string> caption, Func<int, string> image )
	{
		read = get;
		write = set;
		name = caption;
		thumbnail = image;
		count = total;
		CircuitSheetPhrase.Set( AddChild<Label>( "choice-heading" ), title );
		var line = AddChild<Panel>( "choice-line" );
		var toggle = line.AddChild<Panel>( "choice-toggle" );
		toggle.Tooltip = speaker is null
			? CircuitSheetPhrase.Resolve( "#circuit.setting.tip_model" )
			: CircuitSheetPhrase.Resolve( "#circuit.setting.tip_sound" );
		current = toggle.AddChild<Label>( "choice-current" );
		arrow = toggle.AddChild<IconPanel>( "choice-icon" );
		toggle.AddEventListener( "onclick", e =>
		{
			e.StopPropagation();
			if ( options is null ) Expand();
			else Collapse();
		} );
		if ( speaker is not null )
		{
			var preview = line.AddChild<Panel>( "sound-preview" );
			preview.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.setting.tip_sound_preview" );
			listen = preview.AddChild<IconPanel>( "choice-icon" );
			listen.Text = "volume_up";
			preview.AddEventListener( "onclick", e => { e.StopPropagation(); Preview(); } );
		}
		Collapse();
	}

	public static void AddSound( Panel parent, CircuitSoundEmitterDraft draft )
	{
		var picker = parent.AddChild<CircuitChoicePicker>( "circuit-sound" );
		picker.speaker = draft;
		picker.Setup( "#circuit.setting.sound_file", CircuitSounds.Count,
			() => CircuitSounds.Index( draft.Sound ), index => draft.Sound = CircuitSounds.Path( index ),
			index => CircuitSounds.Name( index ), null );
	}

	void Caption( Label label, int index )
	{
		if ( index < 0 || index >= count ) CircuitSheetPhrase.Set( label, "#circuit.setting.choose" );
		else if ( speaker is null ) CircuitSheetPhrase.Set( label, name( index ) );
		else label.Text = name( index );
	}

	void Collapse()
	{
		options?.Delete( true );
		options = null;
		arrow.Text = "expand_more";
		selected = read();
		Caption( current, selected );
	}

	void Expand()
	{
		arrow.Text = "expand_less";
		options = AddChild<Panel>( "choice-options" );
		for ( var i = 0; i < count; i++ ) Option( i );
	}

	void Option( int index )
	{
		var row = options.AddChild<Panel>( "choice-option" );
		row.SetClass( "selected", selected == index );
		var path = thumbnail?.Invoke( index );
		if ( !string.IsNullOrEmpty( path ) ) row.AddChild<Image>( "choice-thumb" ).SetTexture( $"thumb:{path}" );
		Caption( row.AddChild<Label>( "choice-name" ), index );
		row.AddChild<IconPanel>( "choice-check" ).Text = "check";
		row.AddEventListener( "onclick", e =>
		{
			e.StopPropagation();
			if ( retired || options is null || row.Parent != options ) return;
			if ( selected != read() ) { Collapse(); return; }
			StopPreview();
			if ( selected != index ) write( index );
			Collapse();
		} );
	}

	void Preview()
	{
		if ( sample is not null ) { StopPreview(); return; }
		if ( retired || selected != read() || selected < 0 || selected >= count ) return;
		var path = CircuitSounds.Path( selected );
		if ( !CircuitSounds.Mounted( path ) ) { listen.Text = "volume_off"; return; }
		sample = global::Sandbox.Sound.Play( path );
		if ( sample is null ) return;
		sample.Volume = Math.Clamp( speaker.Volume, 0f, 1f );
		sample.Pitch = Math.Clamp( speaker.Pitch, 0.5f, 2f );
		stopAt = Time.NowDouble + 3;
		listen.Text = "stop";
	}

	void StopPreview()
	{
		if ( !retired && listen is not null ) listen.Text = "volume_up";
		if ( sample is null ) return;
		sample.Stop();
		sample = null;
	}

	public override void Tick()
	{
		base.Tick();
		if ( read is null ) return;
		if ( sample is not null && (!IsVisible || !sample.IsPlaying || Time.NowDouble >= stopAt) ) StopPreview();
		if ( selected == read() ) return;
		StopPreview();
		Collapse();
	}

	public override void OnDeleted()
	{
		retired = true;
		StopPreview();
		base.OnDeleted();
	}
}
