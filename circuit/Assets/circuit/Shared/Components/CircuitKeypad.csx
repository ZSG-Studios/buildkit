/// <summary>Use presses one physical key. Only the submitted action goes to the host.</summary>
[Title( "#circuit.component.keypad" ), Icon( "dialpad" )]
public sealed class CircuitKeypad : CircuitComponent, Component.IPressable
{
	public const int Enter = 0;
	public const int Configure = 1;
	public const int Reset = 2;
	float remaining;
	Guid pulseOwner;
	readonly CircuitKeypadInput input = new();
	public string Mask => input.Mask;
	public string DisplayText => input.Display( Time.NowDouble );
	public int HoverKey { get; private set; } = -1;

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Output( "Grant", CircuitType.Bool );
		ports.Output( "Deny", CircuitType.Bool );
	}

	public bool CanPress( IPressable.Event e ) => true;

	public IPressable.Tooltip? GetTooltip( IPressable.Event e )
	{
		var owner = GameObject.Root.GetComponent<Ownable>()?.Owner;
		return CircuitInteract.Keypad( HoverKey, owner is not null && owner == Connection.Local );
	}

	public bool Press( IPressable.Event e )
	{
		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() || !e.Source.IsValid() || e.Source.GameObject.Root != player.GameObject.Root ) return false;
		RefreshAim( player );
		var key = HoverKey;
		if ( key < 0 ) return false;
		CircuitKeypadFace.Press( this, key );
		var owner = GameObject.Root.GetComponent<Ownable>()?.Owner;
		var entry = input.Tap( key, owner is not null && owner == Connection.Local, Time.NowDouble );
		if ( entry >= 0 ) Submit( ActionFor( key ), entry );
		return true;
	}
	public bool Pressing( IPressable.Event e ) => false;
	public void Release( IPressable.Event e ) { }

	public static int ActionFor( int key ) => key == 11 ? Enter : key == 12 ? Configure : key == 13 ? Reset : -1;

	// -2 misses the housing. A gap between keys (-1) keeps the pending entry.
	public int AimedKey( Player player )
	{
		if ( !player.IsValid() || !player.Active || player.Scene != Scene ) return -2;
		var ray = player.EyeTransform.ForwardRay;
		if ( ray.Position.Distance( WorldPosition ) > 144f ) return -2;
		var hit = Scene.Trace.Ray( ray.Position, ray.Project( 128f ) )
			.IgnoreGameObjectHierarchy( player.GameObject ).Run();
		if ( !hit.Hit || !hit.GameObject.IsValid() || hit.GameObject.GetComponentInParent<CircuitKeypad>() != this ) return -2;
		return CircuitKeypadLayout.Pick( GameObject, ray );
	}

	Player viewerPawn;
	void RefreshAim( Player player )
	{
		if ( viewerPawn != player )
		{
			input.Clear();
			viewerPawn = player;
		}
		var key = AimedKey( player );
		HoverKey = key < 0 ? -1 : key;
		input.Refresh( key != -2, Time.NowDouble );
	}

	GameObject idleKeys;
	protected override void OnUpdate()
	{
		RefreshAim( Scene.Camera.IsValid() && Connection.Local is not null ? Player.FindLocalPlayer() : null );
		CircuitKeypadFace.Update( this, HoverKey, DisplayText );
		// Pads outside the two detailed slots retain their physical keys as a single mesh.
		if ( !Scene.Camera.IsValid() || !CircuitKeypadFace.HasHousing( GameObject ) ||
			(idleKeys.IsValid() && idleKeys.GetComponent<ModelRenderer>()?.Model?.IsError != false) )
		{
			if ( idleKeys.IsValid() ) idleKeys.Destroy();
			idleKeys = null;
			return;
		}
		if ( CircuitKeypadFace.IsDetailed( this ) )
		{
			if ( idleKeys.IsValid() && idleKeys.Enabled ) idleKeys.Enabled = false;
			return;
		}
		if ( !idleKeys.IsValid() )
		{
			if ( !CircuitField.Available( "key_idle" ) ) return;
			var model = CircuitLooks.Model( CircuitField.Root + "key_idle.vmdl" );
			if ( model is null || model.IsError ) return;
			idleKeys = new GameObject( false, "circuit_keypad_idle" );
			idleKeys.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
			idleKeys.NetworkMode = NetworkMode.Never;
			idleKeys.AddComponent<ModelRenderer>().Model = model;
		}
		// key_idle is centred on the housing pivot. Lower it below the name tag before revealing it, including after a move.
		idleKeys.WorldTransform = new Transform( WorldTransform.PointToWorld( Vector3.Down * CircuitKeypadLayout.Drop ), WorldRotation, WorldScale );
		if ( !idleKeys.Enabled ) idleKeys.Enabled = true;
	}

	public void Reply( Connection viewer, int result )
	{
		if ( !Networking.IsHost || viewer is null ) return;
		if ( viewer == Connection.Local ) CircuitKeypadInput.Confirm( input, result );
		else using ( Rpc.FilterInclude( viewer ) ) ShowResult( result );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowResult( int result ) => CircuitKeypadInput.Confirm( input, result );

	[Rpc.Host]
	public void Submit( int action, int entry )
	{
		CircuitKeypadHost.Hooks().Submit( new CircuitKeypadRequest { Pad = this, Caller = Rpc.Caller, FromWorld = true, Action = action, Entry = entry } );
	}

	// Only called by the host adapter. Idle keypads stay out of the thinker ring.
	public void Pulse( int result, Guid owner )
	{
		if ( !Networking.IsHost ) return;
		remaining = result == 0 ? 0f : 0.5f;
		pulseOwner = owner;
		Set( "Grant", result == 1 );
		Set( "Deny", result == -1 );
		CircuitHost.Hooks().Thinking( this, remaining > 0 );
	}

	protected override void Think( float delta )
	{
		remaining -= delta;
		if ( remaining <= 0 || GameObject.Root.GetComponent<Ownable>()?.Owner?.Id != pulseOwner )
			Pulse( 0, Guid.Empty );
	}

	protected override void OnEnabled()
	{
		base.OnEnabled();
		if ( Networking.IsHost ) Pulse( 0, Guid.Empty );
	}

	protected override void OnDisabled()
	{
		input.Clear();
		viewerPawn = null;
		HoverKey = -1;
		CircuitKeypadFace.Release( this );
		if ( idleKeys.IsValid() ) idleKeys.Destroy();
		idleKeys = null;
		if ( Networking.IsHost )
		{
			CircuitKeypadHost.Hooks().Forget( this );
			Pulse( 0, Guid.Empty );
		}
		base.OnDisabled();
	}
}

/// <summary>Private local scratch per pad. No saved data or replicated digits.</summary>
public sealed class CircuitKeypadInput
{
	int digits = 1;
	int count;
	bool resetting;
	double expires;
	public string Mask { get; private set; } = "";
	string feedback = "";
	double until;

	// Only the requesting player receives the result. Smart readers have no digit display.
	public static void Confirm( CircuitKeypadInput pad, int result )
	{
		pad?.Feedback( result, Time.NowDouble );
		if ( result == -1 ) global::Sandbox.Sound.Play( "circuit/sounds/denied.sound" );
		else if ( result == 1 || result == 2 || result == 3 ) global::Sandbox.Sound.Play( "circuit/sounds/accepted.sound" );
	}

	public void Feedback( int result, double now )
	{
		feedback = result == 1 ? "GRANTED" : result == -1 ? "DENIED" :
			result == 2 ? "PIN SET" : result == 3 ? "CLEARED" : "";
		until = now + 1.5;
	}

	public string Display( double now ) => Mask.Length > 0 ? Mask :
		now < until && feedback.Length > 0 ? feedback : "ENTER PIN";

	public void Clear()
	{
		digits = 1;
		count = 0;
		resetting = false;
		expires = 0;
		Mask = "";
		until = 0;
	}

	public void Refresh( bool aimed, double now )
	{
		if ( !aimed && until > 0 || (count > 0 || resetting) && (!aimed || now >= expires) ) Clear();
	}

	// -1 means no submission. A leading sentinel preserves zeroes.
	public int Tap( int key, bool owner, double now )
	{
		Refresh( true, now );
		if ( key < 0 || key > 13 || (key >= 12 && !owner) ) return -1;
		until = 0;
		if ( key == 13 )
		{
			var confirmed = resetting;
			Clear();
			if ( confirmed ) return 0;
			resetting = true;
			expires = now + 5.0;
			Mask = "RESET?";
			return -1;
		}
		// Only a physical OK with an empty display requests host authorization.
		// OK during reset cancels confirmation without requesting access.
		if ( key == 11 && count == 0 && !resetting ) return 0;
		if ( resetting ) Clear();
		if ( key >= 11 )
		{
			if ( count < 4 ) return -1;
			var result = digits;
			Clear();
			return result;
		}
		if ( key == 10 )
		{
			if ( count == 0 ) return -1;
			digits /= 10;
			count--;
		}
		else
		{
			if ( count >= 6 ) return -1;
			digits = digits * 10 + key;
			count++;
		}
		Mask = "******".Substring( 0, count );
		expires = now + 20.0;
		return -1;
	}
}
