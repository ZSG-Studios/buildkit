using Sandbox.UI;

/// <summary>District numbers are shared by the placement tools and their authored models.</summary>
public static class CircuitDistrictPicker
{
	public static Panel Add( Panel parent, CircuitDistrictChoice choice )
	{
		var picker = parent.AddChild<CircuitChoicePicker>( "circuit-district" );
		picker.Setup( "#circuit.setting.model_style", 4, choice );
		return picker;
	}

	public static string Name( int index )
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
public sealed class CircuitChoicePicker : CircuitClickPanel
{
	CircuitChoice choice;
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

	public void Setup( string title, int total, CircuitChoice target )
	{
		choice = target;
		count = total;
		CircuitSheetPhrase.Set( AddChild<Label>( "choice-heading" ), title );
		var line = AddChild<Panel>( "choice-line" );
		var toggle = line.AddChild<Panel>( "choice-toggle" );
		toggle.Tooltip = speaker is null
			? CircuitSheetPhrase.Resolve( "#circuit.setting.tip_model" )
			: CircuitSheetPhrase.Resolve( "#circuit.setting.tip_sound" );
		current = toggle.AddChild<Label>( "choice-current" );
		arrow = toggle.AddChild<IconPanel>( "choice-icon" );
		On( toggle, new CircuitClick { Act = "toggle", Stop = true } );
		if ( speaker is not null )
		{
			var preview = line.AddChild<Panel>( "sound-preview" );
			preview.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.setting.tip_sound_preview" );
			listen = preview.AddChild<IconPanel>( "choice-icon" );
			listen.Text = "volume_up";
			On( preview, new CircuitClick { Act = "preview", Stop = true } );
		}
		Collapse();
	}

	public static UIButton AddSound( Panel parent, CircuitSoundEmitterDraft draft )
	{
		var picker = parent.AddChild<CircuitChoicePicker>( "circuit-sound" );
		picker.speaker = draft;
		picker.Setup( "#circuit.setting.sound_file", CircuitSounds.Count, new CircuitSoundChoice { Draft = draft } );
		// A local choice: it silences speech on this machine only, never the Speaker. The button is a plain
		// UIButton, as a subclass would lose its style; the sheet around it handles the click.
		var mute = parent.AddChild<UIButton>( "speech-mute" );
		mute.Text = SpeechLabel();
		mute.Icon = "volume_off";
		return mute;
	}

	public static string SpeechLabel() => CircuitSpeechMute.Muted() ? "#circuit.setting.speech_muted" : "#circuit.setting.speech_mute";

	public static void ToggleSpeech( UIButton mute )
	{
		CircuitSpeechMute.SetMuted( !CircuitSpeechMute.Muted() );
		mute.Text = SpeechLabel();
	}

	protected override void Run( CircuitClick click )
	{
		if ( click.Act == "toggle" )
		{
			if ( options is null ) Expand();
			else Collapse();
		}
		else if ( click.Act == "preview" ) Preview();
		else if ( click.Act == "option" )
		{
			if ( retired || options is null || click.Other.Parent != options ) return;
			if ( selected != choice.Read() ) { Collapse(); return; }
			StopPreview();
			if ( selected != click.Index ) choice.Write( click.Index );
			Collapse();
		}
	}

	void Caption( Label label, int index )
	{
		if ( index < 0 || index >= count ) CircuitSheetPhrase.Set( label, "#circuit.setting.choose" );
		else if ( speaker is null ) CircuitSheetPhrase.Set( label, choice.Caption( index ) );
		else label.Text = choice.Caption( index );
	}

	void Collapse()
	{
		options?.Delete( true );
		options = null;
		arrow.Text = "expand_more";
		selected = choice.Read();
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
		var path = choice.Thumbnail( index );
		if ( !string.IsNullOrEmpty( path ) ) row.AddChild<Image>( "choice-thumb" ).SetTexture( $"thumb:{path}" );
		Caption( row.AddChild<Label>( "choice-name" ), index );
		row.AddChild<IconPanel>( "choice-check" ).Text = "check";
		On( row, new CircuitClick { Act = "option", Stop = true, Index = index, Other = row } );
	}

	void Preview()
	{
		if ( sample is not null ) { StopPreview(); return; }
		if ( retired || selected != choice.Read() || selected < 0 || selected >= count ) return;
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
		if ( choice is null ) return;
		if ( sample is not null && (!IsVisible || !sample.IsPlaying || Time.NowDouble >= stopAt) ) StopPreview();
		if ( selected == choice.Read() ) return;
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

/// <summary>The setting a picker shows and changes, as an object rather than callbacks.</summary>
public class CircuitChoice
{
	public virtual int Read() => 0;
	public virtual void Write( int index ) { }
	public virtual string Caption( int index ) => "";
	public virtual string Thumbnail( int index ) => null;
}

/// <summary>A district choice: its captions are the districts' names.</summary>
public class CircuitDistrictChoice : CircuitChoice
{
	public override string Caption( int index ) => CircuitDistrictPicker.Name( index );
}

/// <summary>The district of a placement draft, with the drafted part's pictures.</summary>
public sealed class CircuitPlacerDistrict : CircuitDistrictChoice
{
	public CircuitPlacer Place { get; set; }
	public override int Read() => Place.District;
	public override void Write( int index ) => Place.District = index;
	public override string Thumbnail( int index ) => CircuitField.PathFor( Place.Entry, index );
}

public sealed class CircuitSoundChoice : CircuitChoice
{
	public CircuitSoundEmitterDraft Draft { get; set; }
	public override int Read() => CircuitSounds.Index( Draft.Sound );
	public override void Write( int index ) => Draft.Sound = CircuitSounds.Path( index );
	public override string Caption( int index ) => CircuitSounds.Name( index );
}

public sealed class CircuitChipDistrict : CircuitDistrictChoice
{
	public CircuitChipTool Tool { get; set; }
	public override int Read() => Tool.District;
	public override void Write( int index ) => Tool.District = index;
	public override string Thumbnail( int index ) => CircuitField.PathFor( "chip", index );
}

public sealed class CircuitDoorDistrict : CircuitDistrictChoice
{
	public CircuitDoorTool Tool { get; set; }
	public override int Read() => Tool.District;
	public override void Write( int index ) => Tool.District = index;
	public override string Thumbnail( int index ) => CircuitDoorMount.ModelFor( Tool.Hardware, index )?.Name;
}
