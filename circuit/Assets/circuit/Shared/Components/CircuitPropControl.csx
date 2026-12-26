/// <summary>
/// Physics: changes how a prop its owner has access to looks and collides: its colour, whether it
/// shows and whether it is solid. The prop is the one wired into Target, else the one it's welded
/// to. A prop that isn't solid stays where it is. It puts the prop back as it was when switched
/// off, unlinked or removed, and leaves it alone while every setting asks for nothing.
/// </summary>
[Title( "#circuit.component.prop_control" ), Icon( "format_paint" )]
public sealed class CircuitPropControl : CircuitComponent
{
	Color ownColour = Color.White;
	/// <summary>The colour to paint the prop; white keeps its own.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.color" )]
	public Color Colour { get => ownColour; set { if ( MayEditSettings( Rpc.Caller ) ) ownColour = value; } }

	bool ownVisible = true;
	[Property, ClientEditable, Title( "#circuit.setting.visible" )]
	public bool Visible { get => ownVisible; set { if ( MayEditSettings( Rpc.Caller ) ) ownVisible = value; } }

	bool ownSolid = true;
	[Property, ClientEditable, Title( "#circuit.setting.solid" )]
	public bool Solid { get => ownSolid; set { if ( MayEditSettings( Rpc.Caller ) ) ownSolid = value; } }

	bool ownToggleOn;
	/// <summary>Whether a press on On switches it on and the next one off, instead of holding.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn { get => ownToggleOn; set { if ( MayEditSettings( Rpc.Caller ) ) ownToggleOn = value; } }

	// What the host asks for; every machine applies it to its own copy of the prop.
	[Sync( SyncFlags.FromHost )] public GameObject Shown { get; set; }
	[Sync( SyncFlags.FromHost )] public Color Tint { get; set; } = Color.White;
	[Sync( SyncFlags.FromHost )] public Color OriginalTint { get; set; } = Color.White;
	[Sync( SyncFlags.FromHost )] public bool Hidden { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Passable { get; set; }

	// A save or a copy taken while it holds a prop carries the changed colour; this is the real one.
	[Property, Hide] public GameObject SavedTarget { get; set; }
	[Property, Hide] public Color? SavedTint { get; set; }

	readonly CircuitSwitch power = new();
	GameObject applied;
	Color restore;
	readonly CircuitPassage passage = new( "control" );

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "On", CircuitType.Bool );
		ports.Input( "Target", CircuitType.Entity );
		ports.Setting( "Color", CircuitType.Vector );
		ports.Setting( "Visible", CircuitType.Bool );
		ports.Setting( "Solid", CircuitType.Bool );
		ports.Output( "Active", CircuitType.Bool );
		ports.Output( "Target", CircuitType.Entity );
	}

	public override string Describe() =>
		(Networking.IsHost && !Wanted().IsValid() ? "Weld it to a prop of yours or wire Target | " : "") + base.Describe();

	/// <summary>The prop it would change now, or null: the wired Target, else the welded prop.</summary>
	public GameObject Wanted()
	{
		var target = IsWired( "Target" ) ? Input( "Target" )?.Entity : CircuitPhysics.Welded( this );
		if ( !target.IsValid() || target == GameObject || ToolMode.IsWorldObject( target ) ) return null;
		if ( !target.Components.Get<Ownable>( FindMode.EverythingInSelfAndAncestors ).IsValid() ) return null;
		if ( !target.Components.Get<ModelRenderer>( FindMode.EverythingInSelf ).IsValid() ) return null;
		if ( target.Components.Get<CircuitComponent>( FindMode.EverythingInSelf ).IsValid() ) return null;

		return CircuitMechanism.Allowed( this, target ) ? target : null;
	}

	protected override void Evaluate() => Decide();

	protected override void Think( float delta ) => Decide();

	/// <summary>Works out what to change and applies it. Host only.</summary>
	public void Decide()
	{
		if ( !Networking.IsHost || !Active ) return;

		var on = !IsWired( "On" ) || power.Read( Bool( "On" ), ToggleOn );
		var colour = Colour;
		if ( IsWired( "Color" ) )
		{
			var rgb = SettingVector( "Color", default );
			colour = new Color( Math.Clamp( rgb.x, 0, 255 ) / 255, Math.Clamp( rgb.y, 0, 255 ) / 255, Math.Clamp( rgb.z, 0, 255 ) / 255 );
		}

		var visible = SettingBool( "Visible", Visible );
		var solid = SettingBool( "Solid", Solid );
		var painted = IsWired( "Color" ) || colour != Color.White;
		var target = on && (painted || !visible || !solid) ? Wanted() : null;
		if ( target.IsValid() && target != Shown && Held( target ) ) target = null;

		if ( target != Shown )
		{
			Release();
			if ( target.IsValid() )
			{
				var current = target.Components.Get<ModelRenderer>( FindMode.EverythingInSelf ).Tint;
				OriginalTint = target == SavedTarget && SavedTint is { } saved ? saved : current;
				SavedTarget = target;
				SavedTint = OriginalTint;
				Shown = target;
			}
		}

		if ( Shown.IsValid() )
		{
			Tint = painted ? colour : OriginalTint;
			Hidden = !visible;
			Passable = !solid;
		}

		Apply();
		Set( "Active", Shown.IsValid() );
		Set( "Target", CircuitValue.Of( Shown ) );
	}

	// Two controls on one prop would each take the other's change for the prop's own look.
	bool Held( GameObject target ) =>
		Scene.GetAllComponents<CircuitPropControl>().Any( x => x != this && x.Shown == target );

	void Release()
	{
		Restore();
		Shown = null;
		SavedTarget = null;
		SavedTint = null;
	}

	protected override void OnUpdate()
	{
		// The host applies on change, and keeps an open prop held in between.
		if ( !Networking.IsHost ) Apply();
		else if ( Passable && applied.IsValid() ) passage.Pass( applied );
	}

	void Apply()
	{
		if ( applied != Shown ) Restore();
		if ( !Shown.IsValid() ) return;

		var renderer = Shown.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
		if ( !renderer.IsValid() ) return;

		if ( applied != Shown )
		{
			applied = Shown;
			restore = OriginalTint;
		}

		var tint = Hidden ? Tint.WithAlpha( 0 ) : Tint;
		if ( renderer.Tint != tint ) renderer.Tint = tint;

		if ( Passable ) passage.Pass( applied );
		else passage.Block();
	}

	void Restore()
	{
		if ( applied.IsValid() )
		{
			var renderer = applied.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
			if ( renderer.IsValid() ) renderer.Tint = restore;
		}

		passage.Block();
		applied = null;
	}

	protected override void OnDisabled()
	{
		if ( Networking.IsHost ) Release();
		else Restore();
		base.OnDisabled();
	}
}
