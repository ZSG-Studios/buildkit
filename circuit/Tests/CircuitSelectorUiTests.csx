using Sandbox.UI;

/// <summary>Exercise the District and Speaker pickers through the real Circuit settings sheet.</summary>
public sealed class CircuitSelectorUiTests
{
	static readonly string[] districts = new[] { "Industrial", "Residential", "Commercial", "Underground" };
	static readonly CircuitSelectorUiTests interaction = new();
	GameObject holder;
	Panel body;
	CircuitCatalogSheet sheet;
	CircuitPlacer place;
	string originalSound;
	string originalSoundLabel;
	string nextSoundLabel;
	string nextSoundPath;
	int phase;

	// The normal synchronous suite verifies the settings structure. Advance handles queued clicks.
	public static string Run()
	{
		var check = new CircuitCheck();
		var panel = new Panel();
		try
		{
			var model = Speaker();
			var settings = panel.AddChild( new CircuitCatalogSheet( model, true ) );
			CheckClosed( check, settings, "circuit-district", districts[1] );
			var sound = CheckClosed( check, settings, "circuit-sound", "Flashlight switch" );
			check.True( sound is not null && Find( sound, "sound-preview" ) is not null &&
				!sound.Descendants.OfType<TextEntry>().Any(), "named Speaker includes local audition and no raw path control" );
			var draft = (CircuitSoundEmitterDraft)CircuitPartSettings.For( model );
			var fields = Game.TypeLibrary.GetSerializedObject( draft ).Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();
			check.Equal( 3, fields.Count, "Speaker's standard sheet retains only Loop, Volume and Pitch fields" );
			check.True( Find( settings, "part-fields" ) is UISheet, "remaining Speaker fields use the standard settings sheet" );

			const string legacy = "sounds/ui/custom_legacy.sound";
			draft.Sound = legacy;
			var legacySettings = panel.AddChild( new CircuitCatalogSheet( model, true ) );
			CheckClosed( check, legacySettings, "circuit-sound", "Choose an option" );
			check.Equal( legacy, draft.Sound, "opening a saved unlisted sound does not rewrite its path" );

			var modes = settings.Descendants.OfType<Label>().Where( p => p.HasClass( "mode-option" ) ).ToList();
			check.True( modes.Count == 2 && modes[0].Text == "Sound" && modes[0].HasClass( "selected" )
				&& modes[1].Text == "Voice", "one Speaker selector defaults to Sound" );
			if ( CircuitVoice.Pending )
			{
				check.True( modes.Count == 2 && !modes[0].HasClass( "voice-pending" ) &&
					modes[1].HasClass( "voice-pending" ) && modes[1].Tooltip == CircuitSheetPhrase.Resolve( "#circuit.voice.pending" ),
					"only Voice is pending in Speaker modes" );
				model.Choose( "output.voice_speaker" );
				check.Equal( "display.sound_emitter", model.Entry, "pending mode cannot replace Sound" );
				check.Equal( legacy, draft.Sound, "pending mode preserves custom Sound" );
				var catalog = panel.AddChild( new CircuitCatalogSheet( new CircuitPlacer( false ) ) );
				var search = Find( catalog, "circuit-search" ) as TextEntry;
				if ( search is null ) return "missing catalog search";
				search.Text = "Voice Speaker";
				catalog.Tick();
				check.True( catalog.Descendants.Any( row => row.HasClass( "circuit-row" ) && row.HasClass( "voice-pending" ) &&
					row.Tooltip == CircuitSheetPhrase.Resolve( "#circuit.voice.pending" ) ), "Voice Speaker search is pending" );
				model.Entry = "output.voice_speaker";
				settings.Tick();
				check.True( Find( settings, "circuit-sound" ) is null && Find( settings, "part-fields" ) is null,
					"legacy Voice selection exposes no editable controls" );
			}
			else
			{
				model.Choose( "output.voice_speaker" );
				settings.Tick();
				CheckClosed( check, settings, "circuit-district", districts[1] );
				check.True( settings.Descendants.OfType<Label>().Any( p => p.HasClass( "mode-option" )
					&& p.HasClass( "selected" ) && p.Text == "Voice" ), "Voice selected" );
				check.True( model.Settings is null && Find( settings, "circuit-sound" ) is null
					&& Find( settings, "part-fields" ) is null, "Voice does not inherit Sound settings" );
			}
			model.Choose( "display.sound_emitter" );
			settings.Tick();
			check.True( Find( settings, "circuit-sound" ) is not null, "returning to Sound restores the picker" );

			model.Choose( "input.button" );
			settings.Tick();
			CheckClosed( check, settings, "circuit-district", districts[1] );
			check.True( Find( settings, "circuit-sound" ) is null, "switching away removes the Speaker controls" );
			return check.Result();
		}
		finally { panel.Delete( true ); }
	}

	// Call once per completed UI frame until the result is no longer WAIT. Always call Cleanup
	// from the caller's finally block so an interrupted run cannot leave its test panel behind.
	public static string Advance()
	{
		try
		{
			var result = interaction.Step();
			if ( result != "WAIT" ) Cleanup();
			return result;
		}
		catch
		{
			Cleanup();
			throw;
		}
	}

	public static string Cleanup()
	{
		interaction.body?.Delete( true );
		if ( interaction.holder.IsValid() ) interaction.holder.Destroy();
		interaction.body = null;
		interaction.sheet = null;
		interaction.holder = null;
		interaction.place = null;
		interaction.originalSound = null;
		interaction.originalSoundLabel = null;
		interaction.nextSoundLabel = null;
		interaction.nextSoundPath = null;
		interaction.phase = 0;
		return "";
	}

	string Step()
	{
		var at = phase++;
		if ( at == 0 )
		{
			if ( !Game.IsPlaying || !Game.ActiveScene.IsValid() || !Networking.IsHost )
				return "selector interaction requires a local Play host";
			holder = new GameObject( false, "circuit_test_selector_ui" );
			holder.NetworkMode = NetworkMode.Never;
			holder.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			var surface = holder.AddComponent<ScreenPanel>();
			holder.Enabled = true;
			body = surface.GetPanel().AddChild<Panel>();
			body.Style.Width = Length.Pixels( 325 );
			body.Style.Height = Length.Percent( 100 );
			body.Style.FlexDirection = FlexDirection.Column;
			body.Style.OverflowY = OverflowMode.Scroll;
			place = Speaker();
			OpenSheet();
			return "WAIT";
		}

		var district = Find( sheet, "circuit-district" );
		var sound = Find( sheet, "circuit-sound" );
		var draft = CircuitPartSettings.For( place ) as CircuitSoundEmitterDraft;
		if ( district is null || sound is null || draft is null ) return "settings sheet lost a selector or its Speaker draft";
		if ( !draft.Loop || Math.Abs( draft.Volume - 0.35f ) > 0.001f || Math.Abs( draft.Pitch - 1.2f ) > 0.001f )
			return "a selector changed unrelated Speaker settings";

		switch ( at )
		{
			case 1:
				originalSound = draft.Sound;
				originalSoundLabel = Current( sound );
				if ( !Closed( district, districts[1] ) || !Closed( sound, originalSoundLabel ) ||
					string.IsNullOrWhiteSpace( originalSound ) || string.IsNullOrWhiteSpace( originalSoundLabel ) )
					return "initial mounted choice is missing";
				return Click( Find( district, "choice-toggle" ) );
			case 2:
				var districtsOpen = Options( district );
				if ( !DistrictOptions( districtsOpen, 1 ) ) return "District order or initial highlight differs";
				return Click( districtsOpen[2] );
			case 3:
				if ( place.District != 2 || !Closed( district, districts[2] ) || draft.Sound != originalSound )
					return "selecting Commercial did not persist, close the list and preserve the sound";
				return Click( Find( sound, "choice-toggle" ) );
			case 4:
				var sounds = Options( sound );
				var active = sounds.Where( p => p.HasClass( "selected" ) ).ToList();
				if ( CircuitSounds.Count != 10 || sounds.Count != CircuitSounds.Count ||
					active.Count != 1 || active[0] != sounds[3] || Caption( active[0] ) != originalSoundLabel )
					return "Speaker list does not identify its saved choice within the ten options";
				for ( var i = 0; i < sounds.Count; i++ )
					if ( Caption( sounds[i] ) != CircuitSounds.Name( i ) ) return "Speaker option caption or order differs at " + i;
				nextSoundLabel = CircuitSounds.Name( 4 );
				nextSoundPath = CircuitSounds.Path( 4 );
				return Click( sounds[4] );
			case 5:
				if ( draft.Sound != nextSoundPath || !Closed( sound, nextSoundLabel ) || place.District != 2 )
					return "choosing a different sound did not persist its path and caption";
				OpenSheet();
				return "WAIT";
			case 6:
				if ( place.District != 2 || !Closed( district, districts[2] ) || !Closed( sound, nextSoundLabel ) ||
					draft.Sound != nextSoundPath )
					return "reopening settings lost a choice or expanded a list";
				return Click( Find( sound, "choice-toggle" ) );
			case 7:
				var selected = Options( sound ).Where( p => p.HasClass( "selected" ) ).ToList();
				if ( selected.Count != 1 || Caption( selected[0] ) != nextSoundLabel )
					return "reopened Speaker list highlights a different choice";
				return Click( Find( sound, "choice-toggle" ) );
			case 8:
				if ( !Closed( sound, nextSoundLabel ) ) return "Speaker close toggled the selected sound";
				return Click( Find( district, "choice-toggle" ) );
			case 9:
				var reopened = Options( district );
				if ( !DistrictOptions( reopened, 2 ) ) return "reopened District list lost the Commercial highlight";
				return Click( reopened[3] );
			case 10:
			case 11:
				if ( at == 10 && CircuitVoice.Pending ) return Click( Find( sheet, "voice-pending" ) );
				if ( place.Entry != "display.sound_emitter" || place.District != 3 || draft.Sound != nextSoundPath ||
					!Closed( district, districts[3] ) || !Closed( sound, nextSoundLabel ) )
					return "second District selection failed or changed the Speaker choice";
				var label = Find( sheet, "placement-label" ) as TextEntry;
				if ( label is null ) return "device label field missing";
				label.Text = "#Pump";
				label.CreateEvent( new PanelEvent( "onchange", label ) );
				phase = 12;
				return "WAIT";
			case 12:
				if ( place.PlacementLabel != "Pump" ) return "label input did not update the sanitized draft";
				return Click( Find( sheet, "placement-clear" ) );
			case 13:
				if ( place.PlacementLabel != "" || (Find( sheet, "placement-label" ) as TextEntry)?.Text != "" )
					return "clear did not reset both label and draft";
				return Click( Find( sheet, "placement-ports" ) );
			case 14:
				var summary = Find( sheet, "placement-summary" ) as Label;
				if ( summary is null || !summary.Text.Contains( "Play" ) ) return "missing Speaker port preview";
				return draft.Sound == nextSoundPath && place.District == 3 ? "" : "identity changes disturbed the Speaker draft";
			default: return "selector interaction exceeded its phase limit";
		}
	}

	void OpenSheet()
	{
		sheet?.Delete( true );
		sheet = body.AddChild( new CircuitCatalogSheet( place, true ) );
	}

	static CircuitPlacer Speaker()
	{
		var model = new CircuitPlacer( false );
		model.Choose( "display.sound_emitter" );
		model.District = 1;
		var draft = (CircuitSoundEmitterDraft)CircuitPartSettings.For( model );
		draft.Sound = CircuitSounds.Path( 3 );
		draft.Loop = true;
		draft.Volume = 0.35f;
		draft.Pitch = 1.2f;
		return model;
	}

	static Panel CheckClosed( CircuitCheck check, Panel settings, string cls, string selected )
	{
		var pickers = settings.Descendants.OfType<Panel>().Where( p => p.HasClass( cls ) ).ToList();
		check.Equal( 1, pickers.Count, cls + " appears exactly once in settings" );
		var picker = pickers.FirstOrDefault();
		check.True( picker is not null && Find( picker, "choice-toggle" ) is not null &&
			!string.IsNullOrWhiteSpace( Current( picker ) ) && Options( picker ).Count == 0,
			cls + " has a current choice and only displays options while open" );
		if ( selected is not null ) check.Equal( selected, Current( picker ), cls + " shows the saved choice" );
		return picker;
	}

	static bool Closed( Panel picker, string expected ) =>
		!string.IsNullOrWhiteSpace( expected ) && Current( picker ) == expected && Options( picker ).Count == 0;

	static bool DistrictOptions( List<Panel> options, int active )
	{
		if ( options.Count != districts.Length ) return false;
		for ( var i = 0; i < districts.Length; i++ )
			if ( Caption( options[i] ) != districts[i] || Find( options[i], "choice-thumb" ) is null ||
				options[i].HasClass( "selected" ) != (i == active) ) return false;
		return true;
	}

	static Panel Find( Panel root, string cls ) => root?.Descendants.OfType<Panel>().FirstOrDefault( p => p.HasClass( cls ) );
	static List<Panel> Options( Panel picker ) => picker.Descendants.OfType<Panel>().Where( p => p.HasClass( "choice-option" ) ).ToList();
	static string Current( Panel picker ) => Caption( Find( picker, "choice-current" ) );
	static string Caption( Panel panel )
	{
		if ( panel is Label label ) return label.Text ?? "";
		return (Find( panel, "choice-name" ) as Label)?.Text ?? "";
	}

	static string Click( Panel panel )
	{
		if ( panel is null ) return "missing selector control";
		panel.CreateEvent( new MousePanelEvent( "onclick", panel, "mouseleft" ) );
		return "WAIT";
	}
}
