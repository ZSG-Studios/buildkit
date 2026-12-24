using Sandbox.UI;

/// <summary>Local, masked input. Never put the entered digits in a label, clipboard or text field.</summary>
public sealed class CircuitKeypadPanel : Panel
{
	static readonly List<CircuitKeypadPanel> open = new();
	GameObject holder;
	CircuitKeypad pad;
	Label mask;
	int entry = 1;
	int count;
	double expires;
	bool resetting;

	public static void Open( CircuitKeypad target )
	{
		if ( !target.IsValid() || !target.Active || Connection.Local is null ||
			!Game.ActiveScene.Camera.IsValid() || open.Count != 0 ) return;
		var go = new GameObject( false, "circuit_keypad_local" );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		try
		{
			var screen = go.AddComponent<ScreenPanel>();
			screen.ZIndex = 100;
			screen.HideInScreenshots = true;
			go.Enabled = true;
			var panel = screen.GetPanel().AddChild<CircuitKeypadPanel>();
			panel.holder = go;
			panel.pad = target;
			panel.BuildKeys();
			open.Add( panel );
		}
		catch
		{
			go.Destroy();
			throw;
		}
	}

	void BuildKeys()
	{
		expires = Time.NowDouble + 20;
		AddClass( "circuit-keypad" );
		StyleSheet.Load( "/circuit/Client/CircuitKeypadPanel.scss" );
		var card = AddChild<Panel>( "pad-card" );
		var title = card.AddChild<Panel>( "pad-row" );
		title.AddChild<Label>( "pad-title" ).Text = "#circuit.component.keypad";
		Key( title, "×", "close" );
		mask = card.AddChild<Label>( "pad-mask" );
		UpdateMask();
		for ( var row = 0; row < 3; row++ )
		{
			var line = card.AddChild<Panel>( "pad-row" );
			for ( var column = 0; column < 3; column++ ) DigitKey( line, 1 + row * 3 + column );
		}
		var bottom = card.AddChild<Panel>( "pad-row" );
		Key( bottom, "⌫", "back" );
		DigitKey( bottom, 0 );
		Key( bottom, "✓", "enter" );
		if ( pad.GameObject.Root.GetComponent<Ownable>()?.Owner == Connection.Local )
		{
			var owner = card.AddChild<Panel>( "pad-row" );
			Key( owner, "#circuit.keypad.set", "set" );
			Key( owner, "#circuit.keypad.clear", "clear" );
		}
		AcceptsFocus = true;
		Focus();
	}

	void Key( Panel line, string text, string action )
	{
		var key = line.AddChild<UIButton>( "pad-key" );
		key.Text = text;
		key.UserData = action;
	}

	void DigitKey( Panel line, int digit ) => Key( line, digit.ToString(), digit.ToString() );

	// Overridden, not subscribed: a script reload drops or kills a stored listener.
	protected override void OnClick( MousePanelEvent e )
	{
		for ( var p = e.Target; p != null && p != this; p = p.Parent )
		{
			if ( !p.HasClass( "pad-key" ) || p.UserData is not string action ) continue;
			e.StopPropagation();
			Press( action );
			return;
		}
	}

	protected override void OnEscape( PanelEvent e )
	{
		e.StopPropagation();
		ClosePad();
	}

	void Press( string action )
	{
		if ( action == "close" ) ClosePad();
		else if ( action == "back" ) Back();
		else if ( action == "enter" ) Send( CircuitKeypad.Enter );
		else if ( action == "set" ) Send( CircuitKeypad.Configure );
		else if ( action == "clear" ) ResetCode();
		else if ( count < 6 )
		{
			entry = entry * 10 + (action[0] - '0');
			count++;
			UpdateMask();
		}
	}

	void Back()
	{
		if ( count > 0 ) { entry /= 10; count--; }
		UpdateMask();
	}

	void UpdateMask()
	{
		resetting = false;
		mask.Text = count == 0 ? "#circuit.keypad.hint" : "●●●●●●".Substring( 0, count );
	}

	void Send( int action )
	{
		if ( !pad.IsValid() || !pad.Active || resetting || count < 4 ) return;
		pad.Submit( action, entry );
		ClosePad();
	}

	void ResetCode()
	{
		if ( !resetting )
		{
			count = 0;
			entry = 1;
			resetting = true;
			mask.Text = "#circuit.keypad.confirm";
			return;
		}
		if ( pad.IsValid() && pad.Active ) pad.Submit( CircuitKeypad.Reset, 0 );
		ClosePad();
	}

	public override bool WantsMouseInput() => true;

	public override void Tick()
	{
		base.Tick();
		if ( !pad.IsValid() || !pad.Active || pad.Scene != Game.ActiveScene || Time.NowDouble >= expires )
			ClosePad();
	}

	void ClosePad()
	{
		entry = 1;
		count = 0;
		pad = null;
		if ( HasFocus ) Blur();
		if ( holder.IsValid() && !holder.IsDestroyed ) holder.Destroy();
	}

	public override void OnDeleted()
	{
		entry = 1;
		open.Remove( this );
		base.OnDeleted();
	}
}
