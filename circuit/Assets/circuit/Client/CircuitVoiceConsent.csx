using Sandbox.UI;

/// <summary>One local surface for the current owner ticket and its temporary clip.</summary>
public sealed class CircuitVoiceConsent : Panel
{
	GameObject holder;
	CircuitVoiceClient client;
	bool interactive;

	public static CircuitVoiceConsent Open( CircuitVoiceClient owner )
	{
		var go = new GameObject( false, "circuit_voice_local" );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		try
		{
			var screen = go.AddComponent<ScreenPanel>();
			screen.ZIndex = 110;
			screen.HideInScreenshots = true;
			go.Enabled = true;
			var panel = screen.GetPanel().AddChild<CircuitVoiceConsent>();
			panel.holder = go;
			panel.client = owner;
			panel.AddClass( "circuit-voice" );
			panel.StyleSheet.Load( "/circuit/Client/CircuitVoiceConsent.scss" );
			return panel;
		}
		catch { go.Destroy(); throw; }
	}

	public void ShowState( string status, CircuitMicrophone source, CircuitComponent device, System.Action allow,
		System.Action stop, System.Action revoke )
	{
		DeleteChildren( true );
		interactive = stop is not null;
		var card = AddChild<Panel>( "voice-card" );
		card.SetClass( "live", status == "#circuit.voice.recording" || status == "#circuit.voice.listening" );
		card.AddChild<Label>( "voice-title" ).Text = status;
		Endpoint( card, "#circuit.component.microphone", source );
		if ( device != source ) Endpoint( card, "#circuit.component.voice_speaker", device );
		var actions = card.AddChild<Panel>( "voice-row" );
		if ( stop is not null ) ButtonFor( actions, allow is null ? "#circuit.voice.stop" : "#circuit.voice.deny", stop );
		if ( revoke is not null ) ButtonFor( actions, "#circuit.voice.revoke", revoke );
		if ( allow is not null ) ButtonFor( actions, "#circuit.voice.allow", allow, true );
	}

	void Endpoint( Panel card, string key, CircuitComponent device )
	{
		var row = card.AddChild<Panel>( "voice-row" );
		row.AddChild<Label>( "voice-kind" ).Text = key;
		row.AddChild<Label>( "voice-id" ).Text = device.WireUUID;
	}

	void ButtonFor( Panel row, string key, System.Action click, bool approval = false )
	{
		var button = row.AddChild<UIButton>( "voice-button" );
		button.Text = CircuitSheetPhrase.Resolve( key );
		var after = RealTime.Now + 0.4;
		bool armed = false;
		button.AddEventListener( "onmousedown", ( PanelEvent e ) => { armed = RealTime.Now >= after; } );
		button.AddEventListener( "onclick", ( PanelEvent e ) =>
		{
			e.StopPropagation();
			if ( !approval || (armed && button.HasHovered && IsVisible) ) click();
			armed = false;
		} );
	}

	public override bool WantsMouseInput() => interactive;
	public override void Tick()
	{
		base.Tick();
		client?.Tick( this );
	}

	public void CloseVoice()
	{
		client = null;
		if ( holder.IsValid() && !holder.IsDestroyed ) holder.Destroy();
	}

	public override void OnDeleted()
	{
		var owner = client;
		client = null;
		owner?.Lost( this );
		base.OnDeleted();
	}
}
