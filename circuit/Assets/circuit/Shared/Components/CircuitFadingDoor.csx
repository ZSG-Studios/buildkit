/// <summary>
/// A fading property on this owned prop or Build Tool blockout. In Timed mode a rising Open starts
/// one interval. Close wins, and a held Open must fall before another opening.
/// </summary>
[Title( "#circuit.component.fading_door" ), Icon( "door_front" )]
public sealed class CircuitFadingDoor : CircuitComponent
{
	float seconds = 3;
	CircuitDoorActivation activation;

	[Property, ClientEditable, Title( "#circuit.setting.activation" )]
	public CircuitDoorActivation Activation
	{
		get => activation;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			if ( value != CircuitDoorActivation.Hold && value != CircuitDoorActivation.Toggle )
				value = CircuitDoorActivation.Timed;
			if ( value == activation ) return;
			activation = value;
			// Consume the present level even if an input update is still queued.
			// Changing a setting is never an Open edge or a client-side collision command.
			if ( !Networking.IsHost || !Active ) return;
			held = Bool( "Open" );
			if ( IsOpen ) RequestClose();
			Refresh();
		}
	}
	float remaining;
	double deadline;
	bool held;
	const float FadeSeconds = 0.18f;
	const float OpenOpacity = 0.55f;
	float opacity = 1;
	bool passing;
	bool closing;
	bool mandatoryClose;
	float retry;
	ModelRenderer panel;
	bool observedFade;
	bool recoverTint;
	readonly CircuitPassage passage = new( "door" );
	bool stale;
	Vector3 localCenter;
	Vector3 localSize;
	bool settling;
	Connection opener;
	readonly HashSet<CircuitPort> drivers = new();
	readonly Dictionary<CircuitWire, CircuitPort> triggers = new();
	int triggerMode;
	Guid undoOwner;
	System.Action<CircuitFadingDoor, Guid> finishUndo;

	[Property, ClientEditable, Title( "#circuit.setting.seconds" ), Range( 0.25f, 30 )]
	public float Seconds
	{
		get => seconds;
		set { if ( MayEditSettings( Rpc.Caller ) ) seconds = Clean( value, 0.25f, 30, 3 ); }
	}

	[Sync( SyncFlags.FromHost )]
	public bool IsOpen { get; set; }

	// A joining peer's renderer snapshot can already be transparent. Only the
	// host sees the unfaded tint at the start of the interval.
	[Sync( SyncFlags.FromHost )]
	public Color OriginalTint { get; set; } = Color.White;

	[Sync( SyncFlags.FromHost )]
	public bool FadeActive { get; set; }

	// BuilderProp persists the renderer itself, including any temporary fade.
	// Carry only its unfaded colour until that renderer has been restored.
	[Property, Hide]
	public Color? SavedBlockTint { get; set; }

	static bool Channel( float value ) => float.IsFinite( value ) && value >= 0f && value <= 1f;

	static bool ValidTint( Color tint ) =>
		Channel( tint.r ) && Channel( tint.g ) && Channel( tint.b ) && Channel( tint.a );

	void RestoreBlockTint()
	{
		var saved = SavedBlockTint;
		SavedBlockTint = null;
		if ( saved is null || !ValidTint( saved.Value ) || GameObject.Root != GameObject ) return;
		var block = GameObject.Components.Get<BuilderProp>( FindMode.EverythingInSelf );
		if ( !block.IsValid() || !block.Enabled || GameObject.Components.Get<Prop>( FindMode.EverythingInSelf ).IsValid() ) return;
		// Generated geometry may not have rebuilt yet. Only the local renderer
		// is needed, and a fade can only have reduced its alpha.
		var renderer = block.Renderer;
		if ( !renderer.IsValid() || !renderer.Enabled || renderer.GameObject != GameObject ) return;
		var current = renderer.Tint;
		var tint = saved.Value;
		if ( !ValidTint( current ) || current.a >= tint.a || MathF.Abs( current.r - tint.r ) > 0.005f ||
			MathF.Abs( current.g - tint.g ) > 0.005f || MathF.Abs( current.b - tint.b ) > 0.005f ) return;
		renderer.Tint = tint;
	}

	void EndFade()
	{
		FadeActive = false;
		SavedBlockTint = null;
	}

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Open", CircuitType.Bool );
		ports.Input( "Close", CircuitType.Bool );
		ports.Input( "Toggle", CircuitType.Bool );
		ports.Setting( "Seconds", CircuitType.Number );
		ports.Setting( "Activation", CircuitType.Number );
		ports.Output( "IsOpen", CircuitType.Bool );
	}

	// Capture the exact wire and output objects. A surviving first wire cannot keep
	// a timed or toggled door open after another input was removed or replaced.
	bool OpenDrivers( Connection owner, bool requireHigh, bool capture )
	{
		if ( owner == null || Owner != owner || CircuitDoorDevice.Driver( this, triggerPort, drivers, requireHigh ) != owner ) return false;
		if ( capture ) triggers.Clear();
		else if ( triggers.Count != drivers.Count ) return false;
		foreach ( var wire in Wires )
		{
			if ( wire == null || !string.Equals( wire.Input, triggerPort, StringComparison.OrdinalIgnoreCase ) ) continue;
			var source = wire.Source as CircuitComponent;
			var output = source.Ports.FindOutput( wire.Output );
			if ( capture )
			{
				triggers[wire] = output;
				triggerMode = wire.Combine;
			}
			else if ( wire.Combine != triggerMode || !triggers.TryGetValue( wire, out var saved ) || saved != output ) return false;
		}
		return true;
	}

	bool Authorized() => OpenDrivers( opener, false, false );

	// The input that opened it, and whether Toggle did: then only Toggle or Close shuts it.
	string triggerPort = "Open";
	bool toggleHeld;

	CircuitDoorActivation Mode => triggerPort == "Toggle" ? CircuitDoorActivation.Toggle :
		(CircuitDoorActivation)Math.Clamp( (int)SettingNumber( "Activation", (int)Activation ), 0, 2 );

	float Duration => Clean( (float)SettingNumber( "Seconds", Seconds ), 0.25f, 30, 3 );

	protected override void Evaluate()
	{
		if ( !Networking.IsHost || !Active || CatalogId != "control.fading_door" ) return;
		// Closing publishes IsOpen before detach. Feedback must not reopen this prop.
		if ( finishUndo is not null )
		{
			if ( SameAttachment() ) return;
			CancelUndo();
		}
		var high = Bool( "Open" );
		var rise = high && !held && !settling;
		held = high;
		var toggle = Bool( "Toggle" );
		var flipped = toggle && !toggleHeld && !settling;
		toggleHeld = toggle;
		if ( flipped && IsOpen )
		{
			RequestClose();
			return;
		}
		if ( IsOpen && (Bool( "Close" ) || !Authorized()) )
		{
			RequestClose();
			return;
		}

		if ( IsOpen )
		{
			if ( mandatoryClose ) return;
			// A blocked Toggle-off still counts as off for the next pulse.
			if ( (Mode == CircuitDoorActivation.Hold && !high) ||
				(Mode == CircuitDoorActivation.Toggle && rise && !closing) )
			{
				TryClose();
				return;
			}
			if ( rise && (closing || Mode == CircuitDoorActivation.Timed) &&
				OpenDrivers( opener, true, false ) )
			{
				// Keep the passage open without publishing another opening edge.
				if ( closing ) ResetClose();
				if ( Mode == CircuitDoorActivation.Timed )
				{
					remaining = Duration;
					deadline = Time.NowDouble + remaining;
				}
			}
			return;
		}

		if ( (rise || flipped) && !Bool( "Close" ) )
		{
			var owner = Owner;
			triggerPort = flipped ? "Toggle" : "Open";
			if ( OpenDrivers( owner, true, true ) && Passage( true ) )
			{
				opener = owner;
				ResetClose();
				remaining = Duration;
				deadline = Time.NowDouble + remaining;
				IsOpen = true;
				CircuitHost.Hooks().Thinking( this, true );
				Set( "IsOpen", true );
				return;
			}
		}
		if ( !IsOpen && !settling ) CircuitHost.Hooks().Thinking( this, false );
	}

	protected override void Think( float delta )
	{
		if ( !Networking.IsHost ) return;
		if ( finishUndo is not null && !SameAttachment() ) CancelUndo();
		if ( settling )
		{
			held = Bool( "Open" );
			settling = false;
		}
		if ( !IsOpen )
		{
			CircuitHost.Hooks().Thinking( this, false );
			return;
		}
		if ( float.IsFinite( delta ) && delta > 0 )
		{
			remaining -= delta;
			if ( closing ) retry -= delta;
		}
		if ( !mandatoryClose && (!Authorized() || Bool( "Close" )) )
		{
			RequestClose();
			return;
		}
		if ( closing || (Mode == CircuitDoorActivation.Timed && (remaining <= 0 || Time.NowDouble >= deadline)) ) TryClose();
	}

	// The server supplies a stateless completion, never the retiring undo marker.
	public void RequestUndo( Guid ownerId, System.Action<CircuitFadingDoor, Guid> complete )
	{
		if ( !Networking.IsHost || complete is null || finishUndo is not null || ownerId == Guid.Empty ) return;
		undoOwner = ownerId;
		if ( !SameAttachment() )
		{
			CancelUndo();
			return;
		}
		finishUndo = complete;
		if ( IsOpen || passing ) RequestClose();
		else CompleteUndo();
	}

	bool SameAttachment()
	{
		return GameObject.IsValid() && !GameObject.IsDestroyed && Owner is not null && Owner.Id == undoOwner &&
			CircuitHost.Hooks().CanBuild( Connection.Find( undoOwner ), GameObject ) == true &&
			GameObject.Components.Get<CircuitFadingDoor>( FindMode.EverythingInSelf ) == this;
	}

	void CancelUndo()
	{
		finishUndo = null;
		undoOwner = Guid.Empty;
	}

	void CompleteUndo()
	{
		var complete = finishUndo;
		var owner = undoOwner;
		CancelUndo();
		complete?.Invoke( this, owner );
	}

	void ResetClose()
	{
		closing = false;
		mandatoryClose = false;
		retry = 0;
	}

	void RequestClose()
	{
		// A mandatory close takes precedence even during the retry delay.
		mandatoryClose = true;
		TryClose();
	}

	// Check only a closing panel, under the existing per-owner and global trace limits.
	// Leave it passable while occupied or while no query can be spent.
	void TryClose()
	{
		if ( closing && retry > 0 ) return;
		closing = true;
		retry = 0.1f;
		if ( passing )
		{
			if ( !MayQuery() ) return;
			var scale = WorldScale;
			var center = WorldPosition + WorldRotation * (localCenter * scale);
			var size = localSize * scale;
			var extent = new Vector3( MathF.Abs( size.x ), MathF.Abs( size.y ), MathF.Abs( size.z ) );
			var hit = Scene.Trace.Box( extent, center, center + WorldRotation.Forward * 0.01f )
				.Rotated( WorldRotation ).WithTag( "player" ).IgnoreGameObjectHierarchy( GameObject ).Run();
			if ( hit.Hit || hit.StartedSolid ) return;
		}
		Shut();
		if ( finishUndo is not null ) CompleteUndo();
	}

	void Shut()
	{
		opener = null;
		triggers.Clear();
		drivers.Clear();
		remaining = 0;
		ResetClose();
		IsOpen = false;
		Passage( false );
		CircuitHost.Hooks().Thinking( this, false );
		Set( "IsOpen", false );
	}

	// Only the host prop's own procedural renderer and collision. Leave Prop.Tint,
	// model, motion setting, velocity, transform and every neighbouring root alone.
	bool Passage( bool open )
	{
		if ( !open )
		{
			RestoreCollision();
			if ( opacity < 0.35f ) Paint( 0.35f );
			if ( Networking.IsHost && opacity == 1f ) EndFade();
			return true;
		}

		var prop = GameObject.Components.Get<Prop>( FindMode.EverythingInSelf );
		var block = GameObject.Components.Get<BuilderProp>( FindMode.EverythingInSelf );
		ModelRenderer renderer;
		Model model;
		if ( block.IsValid() )
		{
			// Builder pieces own their generated model. Never substitute a Prop or a neighbouring renderer.
			if ( prop.IsValid() || !CircuitDoorTarget.ReadyBlock( block, GameObject ) ) return false;
			renderer = block.Renderer;
			model = renderer.Model;
		}
		else
		{
			if ( !prop.IsValid() || !prop.Active || prop.Model is null || prop.Model.IsError ) return false;
			renderer = GameObject.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
			if ( !renderer.IsValid() || !renderer.Enabled ) return false;
			model = prop.Model;
		}
		if ( opacity == 1f ) panel = renderer;
		if ( !panel.IsValid() || panel != renderer ) return false;

		var body = GameObject.Components.Get<Rigidbody>( FindMode.EverythingInSelf );
		var physics = body.IsValid() && body.Active ? body.PhysicsBody : null;
		var bounds = model.Bounds;
		localCenter = bounds.Center;
		localSize = bounds.Size;
		var solid = 0;
		foreach ( var collider in GameObject.Components.GetAll<Collider>( FindMode.EverythingInSelf ) )
		{
			if ( !collider.Active || collider.IsTrigger ) continue;
			// Include extra colliders on the same prop without walking children.
			var shape = collider.LocalBounds;
			var min = localCenter - localSize * 0.5f;
			var max = localCenter + localSize * 0.5f;
			min = new Vector3( MathF.Min( min.x, shape.Mins.x ), MathF.Min( min.y, shape.Mins.y ), MathF.Min( min.z, shape.Mins.z ) );
			max = new Vector3( MathF.Max( max.x, shape.Maxs.x ), MathF.Max( max.y, shape.Maxs.y ), MathF.Max( max.z, shape.Maxs.z ) );
			localCenter = (min + max) * 0.5f;
			localSize = max - min;
			solid++;
		}

		if ( solid == 0 && physics is null && !passing ) return false;
		if ( Networking.IsHost )
		{
			// A restore can replay FadeActive after activation, even before the next update.
			// Only a partial local fade needs the previous tint when reversing.
			if ( !passing && opacity == 1f )
			{
				OriginalTint = panel.Tint;
				if ( block.IsValid() && ValidTint( OriginalTint ) ) SavedBlockTint = OriginalTint;
			}
			FadeActive = true;
		}
		passing = true;
		// Never disable the body or its shapes: whatever is welded or roped to the door hangs on them.
		passage.Pass( GameObject );
		return true;
	}

	void RestoreCollision()
	{
		passing = false;
		passage.Block();
	}

	void Paint( float alpha )
	{
		opacity = alpha;
		if ( panel.IsValid() )
			panel.Tint = alpha == 1f ? OriginalTint : OriginalTint.WithAlpha( OriginalTint.a * alpha );
		if ( Networking.IsHost && !passing && alpha == 1f ) EndFade();
		// Keep the prop renderer enabled. Blueprint persists Enabled, while Prop.Tint restores the saved colour.
	}

	// A late join during fade-in has no local opening edge. Repair that snapshot
	// once, even if the native renderer becomes available a few frames later.
	void ObserveFade()
	{
		if ( passing )
		{
			observedFade = true;
			recoverTint = false;
			return;
		}
		if ( IsOpen )
		{
			// The stock body may still be building. Remember the snapshot if
			// it closes before this peer can enter the passage.
			recoverTint = true;
			return;
		}
		if ( !FadeActive ) observedFade = false;
		else if ( !observedFade )
		{
			observedFade = true;
			recoverTint = opacity == 1f;
		}
		if ( !recoverTint ) return;
		var block = GameObject.Components.Get<BuilderProp>( FindMode.EverythingInSelf );
		var prop = GameObject.Components.Get<Prop>( FindMode.EverythingInSelf );
		if ( block.IsValid() == prop.IsValid() ) return;
		var renderer = block.IsValid() ? block.Renderer : GameObject.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
		if ( !renderer.IsValid() || renderer.GameObject != GameObject || !renderer.Enabled ) return;
		renderer.Tint = OriginalTint;
		recoverTint = false;
	}

	// Presentation only. The host's opening edge, never the animation, controls collision.
	public void AdvanceFade( float delta )
	{
		if ( !float.IsFinite( delta ) || delta <= 0 ) return;
		var step = (1f - OpenOpacity) * (delta / FadeSeconds);
		var next = passing ? Math.Max( OpenOpacity, opacity - step ) : Math.Min( 1f, opacity + step );
		if ( next != opacity ) Paint( next );
		else if ( !passing && opacity == 1f && Networking.IsHost && !IsOpen && FadeActive )
			EndFade(); // Retire a restored flag without repainting a closed prop.
	}

	protected override void OnUpdate()
	{
		if ( CatalogId != "control.fading_door" ) return;
		if ( !Networking.IsHost )
		{
			if ( passing != IsOpen ) Passage( IsOpen );
			ObserveFade();
		}
		if ( passing ) passage.Pass( GameObject );
		else if ( stale )
		{
			// A copy taken while open carries the tags; the welds exist by the first update.
			stale = false;
			passage.Clear( GameObject );
		}
		AdvanceFade( Time.Delta );
	}

	protected override void OnEnabled()
	{
		if ( CatalogId == "control.fading_door" )
		{
			stale = true;
			if ( Networking.IsHost )
			{
				// A pasted copy is solid at once; what's welded to it follows on the first update.
				passage.Clear( GameObject );
				IsOpen = false;
				FadeActive = false;
				RestoreBlockTint();
				ResetClose();
				settling = WireInto( "Open" ) is not null;
				held = settling;
				toggleHeld = Bool( "Toggle" );
				triggerPort = "Open";
			}
			else
			{
				if ( IsOpen && Passage( true ) ) Paint( OpenOpacity );
				ObserveFade();
			}
		}
		base.OnEnabled();
	}

	protected override void OnDisabled()
	{
		CancelUndo();
		if ( passing ) RestoreCollision();
		if ( opacity != 1f ) Paint( 1f );
		if ( Networking.IsHost && IsOpen ) Shut();
		observedFade = false;
		recoverTint = false;
		panel = null;
		base.OnDisabled();
	}
}
