/// <summary>
/// Input: a button anyone can press with Use. Out is the "on" value while held (or, in toggle
/// mode, flips between on and off with each press), else the "off" value. Out is also a Sandbox
/// signal output. A wired Filter or Lock refuses presses; User says who tried last.
/// </summary>
[Title( "#circuit.component.button" ), Icon( "smart_button" )]
public sealed class CircuitButton : CircuitComponent, Component.IPressable
{
	float onValue = 1;
	float offValue;
	bool toggle;
	bool initialized;
	readonly List<Guid> holders = new();
	public override bool Thinks => true;

	/// <summary>
	/// Whether each press flips the button, rather than it being on only while held.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.toggle" )]
	public bool Toggle
	{
		get => toggle;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			if ( value == toggle ) return;
			toggle = value;
			// IsOn can deserialize before Toggle. Only a subsequent host edit resets a latch.
			if ( !Networking.IsHost || !initialized ) return;
			if ( holders.Count > 0 ) CircuitHost.Hooks().Thinking( this, false );
			holders.Clear();
			IsOn = false;
			Refresh();
		}
	}

	/// <summary>
	/// Out while on (±1,000,000).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.on_value" )]
	public float OnValue
	{
		get => onValue;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			onValue = Clean( value, -1000000, 1000000, 1 );
			Refresh();
		}
	}

	/// <summary>
	/// Out while off (±1,000,000).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.off_value" )]
	public float OffValue
	{
		get => offValue;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			offValue = Clean( value, -1000000, 1000000, 0 );
			Refresh();
		}
	}

	/// <summary>
	/// Whether the button is on now. Set by the host.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide]
	public bool IsOn { get; set; }

	/// <summary>
	/// The button's value, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Filter", CircuitType.Entity );
		ports.Input( "Lock", CircuitType.Bool );
		ports.Input( "Toggle", CircuitType.Bool );
		ports.Input( "Reset", CircuitType.Bool );
		ports.Output( "Out", CircuitType.Number, native: true );
		ports.Output( "Active", CircuitType.Bool );
		ports.Output( "Denied", CircuitType.Bool );
		ports.Output( "User", CircuitType.Entity );
	}

	protected override SignalOutput NativeOutput( string id ) => id == "Out" ? Out : null;

	// Level of the Toggle and Reset inputs at the last evaluation, so only a rise acts.
	bool toggleHeld;
	bool resetHeld;
	float denied;
	// Hold mode only: on because Toggle flipped it, so no released press turns it off.
	bool latched;

	// A Toggle or Reset that is on when the button arrives was already on when it was saved.
	public void SampleRestoredInput( string input )
	{
		if ( !Networking.IsHost || !Bool( input ) ) return;
		if ( input == "Toggle" ) toggleHeld = true;
		else if ( input == "Reset" ) resetHeld = true;
	}

	protected override void Evaluate()
	{
		var flip = Bool( "Toggle" );
		var reset = Bool( "Reset" );
		var flipped = flip && !toggleHeld;
		var cleared = reset && !resetHeld;
		toggleHeld = flip;
		resetHeld = reset;
		if ( Bool( "Lock" ) && holders.Count > 0 )
		{
			holders.Clear();
			if ( !Toggle ) IsOn = false;
		}
		if ( cleared )
		{
			holders.Clear();
			IsOn = false;
			latched = false;
		}
		else if ( flipped ) latched = IsOn = !IsOn;
		Set( "Out", (double)(IsOn ? OnValue : OffValue) );
		Set( "Active", IsOn );
	}

	/// <summary>A press by <paramref name="caller"/> that passed the build rules: false when Lock or Filter refuses it.</summary>
	public bool Admit( Connection caller )
	{
		var pawn = Player.FindForConnection( caller )?.GameObject;
		Set( "User", CircuitValue.Of( pawn ) );
		// The owner always passes their own filter; Lock still holds.
		var admitted = !Bool( "Lock" ) && (caller == Owner || FilterAllows( "Filter", pawn ));
		denied = admitted ? 0f : 0.5f;
		Set( "Denied", !admitted );
		CircuitHost.Hooks().Thinking( this, true );
		return admitted;
	}

	/// <summary>
	/// A press starting (<paramref name="down"/>) or ending. Host only.
	/// </summary>
	public void Push( bool down )
	{
		if ( !Networking.IsHost ) return;
		latched = false;

		if ( Toggle )
		{
			if ( down ) IsOn = !IsOn;
		}
		else
		{
			IsOn = down;
		}

		Refresh();
	}

	GameObject cap;
	float travel;
	protected override void OnUpdate()
	{
		if ( !Scene.Camera.IsValid() || !CircuitField.Uses( GameObject, "button" ) ||
			GameObject.GetComponent<ModelRenderer>()?.Model?.IsError != false ||
			(cap.IsValid() && cap.GetComponent<ModelRenderer>()?.Model?.IsError != false) )
		{
			if ( cap.IsValid() ) cap.Destroy();
			cap = null;
			return;
		}
		if ( !cap.IsValid() )
		{
			if ( !CircuitField.Available( "button_cap" ) ) return;
			var model = CircuitLooks.Model( CircuitField.Root + "button_cap.vmdl" );
			if ( model is null || model.IsError ) return;
			cap = new GameObject( true, "circuit_press_cap" );
			cap.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
			cap.NetworkMode = NetworkMode.Never;
			cap.AddComponent<ModelRenderer>().Model = model;
		}
		travel += ( (IsOn ? 1f : 0f) - travel ) * Math.Clamp( Time.Delta * 18f, 0f, 1f );
		cap.WorldTransform = new Transform( WorldTransform.PointToWorld( new Vector3( 0.84f - 0.34f * travel, 0, 0 ) ), WorldRotation, WorldScale );
	}
	protected override void OnEnabled()
	{
		// Attach may immediately emit Out. A saved Hold has no live pressers.
		if ( Networking.IsHost )
		{
			initialized = true;
			if ( !Toggle ) IsOn = false;
		}
		base.OnEnabled();
		if ( Networking.IsHost ) CircuitHost.Hooks().Thinking( this, false );
	}

	protected override void OnDisabled()
	{
		holders.Clear();
		if ( Networking.IsHost && !Toggle ) IsOn = false;
		if ( cap.IsValid() ) cap.Destroy();
		base.OnDisabled();
	}

	public bool CanPress( IPressable.Event e ) => true;

	public IPressable.Tooltip? GetTooltip( IPressable.Event e ) => CircuitInteract.Button( this );

	public bool Press( IPressable.Event e )
	{
		PushOnHost( true );
		return true;
	}

	public bool Pressing( IPressable.Event e ) => !Toggle;

	public void Release( IPressable.Event e ) => PushOnHost( false );

	/// <summary>
	/// The host checks reach and rate on press. Releasing only one's own hold must
	/// still work after moving out of reach or consuming the last press allowance.
	/// </summary>
	[Rpc.Host]
	public void PushOnHost( bool down ) => PressFrom( Rpc.Caller, down );

	public void PressFrom( Connection caller, bool down )
	{
		if ( !Networking.IsHost || caller is null || !Active ) return;
		if ( !down )
		{
			if ( holders.Remove( caller.Id ) && holders.Count == 0 ) EndHold();
			return;
		}
		var press = CircuitHost.Hooks().Press;
		if ( CircuitHost.Hooks().Host is null || !press( this, caller ) || !Admit( caller ) ) return;
		if ( !Toggle )
		{
			if ( holders.Contains( caller.Id ) ) return;
			holders.Add( caller.Id );
		}
		var before = IsOn;
		Push( true );
		if ( Active && before != IsOn ) Click();
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void Click()
	{
		if ( Active && Scene.Camera.IsValid() && Scene.Camera.WorldPosition.Distance( WorldPosition ) < 320 )
			global::Sandbox.Sound.Play( "circuit/sounds/button.sound", WorldPosition );
	}

	protected override void Think( float delta )
	{
		for ( int i = holders.Count - 1; i >= 0; i-- )
			if ( Connection.Find( holders[i] ) is null ) holders.RemoveAt( i );
		if ( denied > 0 )
		{
			denied = Math.Max( 0f, denied - delta );
			if ( denied == 0 ) Set( "Denied", false );
		}
		// A player who left takes their pawn with them: say so down the wires.
		var user = Output( "User" )?.Entity;
		if ( user is not null && !user.IsValid() ) Set( "User", CircuitValue.Of( (GameObject)null ) );
		if ( holders.Count == 0 ) EndHold();
	}

	void EndHold()
	{
		if ( denied <= 0 && !(Output( "User" )?.Entity).IsValid() ) CircuitHost.Hooks().Thinking( this, false );
		if ( !Toggle && IsOn && !latched ) Push( false );
	}
}
