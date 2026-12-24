/// <summary>Only the equipped local player drives the first-person tablet. No feed is networked.</summary>
[Title( "#access.weapon.tablet.name" )]
[Description( "#access.weapon.tablet.description" )]
[Icon( "tablet" )]
public sealed class AccessTabletWeapon : BaseSandboxWeapon
{
	[Property] public Sandbox.Animation.Graph HoldGraph { get; set; }
	readonly AccessHandPose pose = new();
	public AccessTabletWeapon() { UsesAmmo = false; }
	protected override bool OnAdding( Sandbox.BaseInventoryComponent inventory ) =>
		AccessGameItems.Allows( "tablet" ) && base.OnAdding( inventory );
	protected override bool OnCanPickup( Sandbox.BaseInventoryComponent inventory ) =>
		AccessGameItems.Allows( "tablet" ) && base.OnCanPickup( inventory );
	protected override bool OnCanSwitchTo() => AccessGameItems.Allows( "tablet" ) && base.OnCanSwitchTo();
	public override bool CanControl( Player player ) => AccessGameItems.Allows( "tablet" ) && base.CanControl( player );

	public bool Focused { get; private set; }
	bool secondary;
	int pending;
	double lastControl;
	GameObject rig;
	AccessTabletView viewer;
	bool showing;
	bool drawing;
	readonly AccessGrip grip = new();
	SkinnedModelRenderer driver;
	SkinnedModelRenderer arms;
	ModelRenderer item;
	double changed;
	bool raised;
	float origin;
	float blend;

	bool Local()
	{
		if ( !Active || IsProxy || !AccessGameItems.Allows( "tablet" ) ) return false;
		var player = GetComponentInParent<Player>( true );
		return player.IsValid() && player.IsLocalPlayer && player.Health > 0 &&
			player.GetComponent<PlayerInventory>()?.ActiveWeapon == this;
	}

	protected override void OnControl()
	{
		if ( !Local() || Game.IsMainMenuVisible || InspectCursor.IsOpen )
		{
			ResetInput();
			return;
		}
		lastControl = Time.NowDouble;
		Focused = Input.Down( "attack1" ) && !Input.Released( "attack1" );
		var down = Input.Down( "attack2" );
		if ( Focused && blend >= 1f && !secondary && Input.Pressed( "attack2" ) ) pending = 1;
		secondary = down;
	}

	void ResetInput()
	{
		Focused = false;
		secondary = false;
		pending = 0;
	}

	void Hide()
	{
		if ( !showing ) return;
		showing = false;
		if ( viewer.IsValid() ) viewer.Hide();
	}

	void ClearGrip()
	{
		grip.Clear();
		raised = false;
		origin = blend = 0;
	}

	void Bind( GameObject model )
	{
		Hide();
		ClearGrip();
		viewer = null;
		driver = null;
		arms = null;
		item = null;
		rig = model;
		if ( !rig.IsValid() ) return;
		foreach ( var part in rig.GetAllObjects( true ) )
		{
			if ( part.Name == "access_grip_driver" ) driver = part.GetComponent<SkinnedModelRenderer>( true );
			if ( part.Name == "access_grip_arms" ) arms = part.GetComponent<SkinnedModelRenderer>( true );
			if ( part.Name == "access_grip_item" ) item = part.GetComponent<ModelRenderer>( true );
		}
	}

	void Pose( CameraComponent camera )
	{
		// Rebuild from the resting electronic grip each frame. Move both skeletons together
		// around the tablet centre so the palm and fingertips keep their original contact.
		grip.Draw( driver, arms, item, true, false, 0, true );
		var now = Time.NowDouble;
		if ( raised != Focused )
		{
			origin = blend;
			changed = now;
			raised = Focused;
		}
		var t = Math.Clamp( (float)(now - changed) / 0.2f, 0f, 1f );
		t = t * t * (3f - 2f * t);
		blend = raised ? origin + (1f - origin) * t : origin * (1f - t);
		if ( blend <= 0f ) return;

		// The glass faces local -X. Follow the native viewmodel's field-of-view correction
		// but remove weapon sway at full raise. Never move the scene camera.
		var center = camera.WorldPosition + camera.WorldRotation.Forward * (10.5f * rig.WorldScale.x);
		var turn = Rotation.Slerp( Rotation.Identity, camera.WorldRotation * item.WorldRotation.Inverse, blend );
		var position = Vector3.Lerp( item.WorldPosition, center, blend, false );
		driver.WorldRotation = turn * driver.WorldRotation;
		// Measure after rotating because the native root scales only its depth axis.
		driver.WorldPosition += position - item.WorldPosition;
		arms.LocalPosition = driver.LocalPosition;
		arms.LocalRotation = driver.LocalRotation;
	}

	protected override void OnPreRender()
	{
		if ( drawing ) return;
		if ( !Local() || !ViewModel.IsValid() )
		{
			if ( rig is not null ) Stow();
			else ResetInput();
			return;
		}
		AccessViewArms.Animate( ViewModel );
		if ( rig != ViewModel ) Bind( ViewModel );
		var camera = Scene.Camera;
		var visible = camera.IsValid() && !camera.RenderExcludeTags.Has( "firstperson" ) &&
			driver.IsValid() && driver.Active && !Game.IsMainMenuVisible && !InspectCursor.IsOpen;
		if ( arms.IsValid() && arms.Enabled != visible ) arms.Enabled = visible;
		if ( item.IsValid() && item.Enabled != visible ) item.Enabled = visible;
		if ( !visible || !arms.IsValid() || !arms.Active || !item.IsValid() || !item.Active )
		{
			ResetInput();
			Hide();
			ClearGrip();
			return;
		}
		if ( Time.NowDouble - lastControl > 0.4 ) ResetInput();
		Pose( camera );
		if ( !viewer.IsValid() )
		{
			viewer = item.GameObject.GetComponent<AccessTabletView>( true );
			if ( !viewer.IsValid() ) viewer = item.GameObject.AddComponent<AccessTabletView>();
		}
		var delta = pending;
		pending = 0;
		showing = true;
		drawing = true;
		try { viewer.Show( Focused && blend >= 1f, delta ); }
		finally { drawing = false; }
	}

	void Stow()
	{
		ResetInput();
		Bind( null );
	}

	protected override void UpdateBodyAnimations( SkinnedModelRenderer body )
	{
		base.UpdateBodyAnimations( body );
		if ( IsActive ) pose.Update( body, HoldGraph );
	}

	protected override void OnHolstered()
	{
		pose.Release();
		Stow();
		base.OnHolstered();
	}

	protected override void OnDisabled()
	{
		pose.Release();
		Stow();
		base.OnDisabled();
	}
}
