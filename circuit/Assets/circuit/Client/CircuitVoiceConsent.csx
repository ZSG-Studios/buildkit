using Sandbox.UI;

/// <summary>One local surface for the current owner ticket and its temporary clip.</summary>
public sealed class CircuitVoiceConsent : Panel
{
	GameObject holder;
	CircuitVoiceClient client;
	bool interactive;
	// What the shown buttons answer: the ticket and saved clip they were built for.
	Guid ticket, clip;
	double after;
	Panel allowButton, stopButton, revokeButton;
	bool armed;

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

	public void ShowState( string status, CircuitMicrophone source, CircuitComponent device, Guid shownTicket,
		Guid shownClip, bool allow, bool stop, bool revoke )
	{
		DeleteChildren( true );
		ticket = shownTicket;
		clip = shownClip;
		after = RealTime.Now + 0.4;
		armed = false;
		interactive = stop;
		var card = AddChild<Panel>( "voice-card" );
		card.SetClass( "live", status == "#circuit.voice.recording" || status == "#circuit.voice.listening" );
		card.AddChild<Label>( "voice-title" ).Text = status;
		Endpoint( card, "#circuit.component.microphone", source );
		if ( device != source ) Endpoint( card, "#circuit.component.voice_speaker", device );
		var actions = card.AddChild<Panel>( "voice-row" );
		stopButton = stop ? ButtonFor( actions, allow ? "#circuit.voice.deny" : "#circuit.voice.stop" ) : null;
		revokeButton = revoke ? ButtonFor( actions, "#circuit.voice.revoke" ) : null;
		allowButton = allow ? ButtonFor( actions, "#circuit.voice.allow" ) : null;
	}

	void Endpoint( Panel card, string key, CircuitComponent device )
	{
		var row = card.AddChild<Panel>( "voice-row" );
		row.AddChild<Label>( "voice-kind" ).Text = key;
		row.AddChild<Label>( "voice-id" ).Text = device.WireUUID;
	}

	UIButton ButtonFor( Panel row, string key )
	{
		var button = row.AddChild<UIButton>( "voice-button" );
		button.Text = CircuitSheetPhrase.Resolve( key );
		return button;
	}

	// Overridden, not subscribed: a script reload drops or kills a stored listener.
	// Allow also needs the press to have begun on it a moment after it appeared.
	protected override void OnMouseDown( MousePanelEvent e )
	{
		armed = false;
		for ( var p = e.Target; p != null && p != this; p = p.Parent )
			if ( p == allowButton ) armed = RealTime.Now >= after;
	}

	protected override void OnClick( MousePanelEvent e )
	{
		for ( var p = e.Target; p != null && p != this; p = p.Parent )
		{
			if ( !p.HasClass( "voice-button" ) ) continue;
			e.StopPropagation();
			var ready = armed && p.HasHovered && IsVisible;
			armed = false;
			if ( p == stopButton ) client?.Stop( ticket );
			else if ( p == revokeButton ) client?.Revoke( ticket, clip );
			else if ( p == allowButton && ready ) client?.Allow( ticket );
			return;
		}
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
