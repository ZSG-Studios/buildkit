using Sandbox.UI;

/// <summary>The host side of the Keys. An object, not a delegate: a script reload moves it to the rebuilt
/// code, but drops a stored delegate.</summary>
public class AccessKeyApi
{
	public virtual bool Turn( BaseSandboxWeapon weapon, Connection caller, bool locking ) => false;
	/// <summary>Asked right after a refused Turn: true only when the caller may use the door and it is already
	/// as they asked.</summary>
	public virtual bool Already() => false;
}

/// <summary>Only the host selects a door and authorizes the requested lock state.</summary>
public sealed class AccessKeyHooks
{
	static readonly AccessKeyHooks hooks = new();
	public static AccessKeyHooks State() => hooks;
	/// <summary>The host side, or null on a client.</summary>
	public AccessKeyApi Host { get; set; }
	public bool Turn( BaseSandboxWeapon weapon, Connection caller, bool locking ) =>
		Host is not null && Host.Turn( weapon, caller, locking );
}

[Title( "#access.weapon.keys.name" )]
[Description( "#access.weapon.keys.description" )]
[Icon( "key" )]
public sealed class AccessKeysWeapon : BaseSandboxWeapon
{
	[Property] public Sandbox.Animation.Graph HoldGraph { get; set; }
	readonly AccessHandPose pose = new();
	public AccessKeysWeapon() { UsesAmmo = false; }
	protected override bool OnAdding( Sandbox.BaseInventoryComponent inventory ) =>
		AccessGameItems.Allows( "keys" ) && base.OnAdding( inventory );
	protected override bool OnCanPickup( Sandbox.BaseInventoryComponent inventory ) =>
		AccessGameItems.Allows( "keys" ) && base.OnCanPickup( inventory );
	protected override bool OnCanSwitchTo() => AccessGameItems.Allows( "keys" ) && base.OnCanSwitchTo();
	public override bool CanControl( Player player ) => AccessGameItems.Allows( "keys" ) && base.CanControl( player );

	readonly AccessGrip grip = new();
	readonly AccessFob viewFob = new();
	readonly AccessFob worldFob = new();
	readonly AccessFob viewSpare = new() { Spare = true };
	readonly AccessFob worldSpare = new() { Spare = true };
	GameObject rig;
	SkinnedModelRenderer driver;
	SkinnedModelRenderer arms;
	ModelRenderer item;
	bool armed;
	double turningUntil;

	bool Local()
	{
		if ( !Active || IsProxy || !AccessGameItems.Allows( "keys" ) ) return false;
		var player = GetComponentInParent<Player>( true );
		return player.IsValid() && player.IsLocalPlayer && player.Health > 0 &&
			player.GetComponent<PlayerInventory>()?.ActiveWeapon == this;
	}

	protected override void OnControl()
	{
		if ( !Local() || Game.IsMainMenuVisible || InspectCursor.IsOpen || Input.Down( "reload" ) )
		{
			armed = false;
			return;
		}
		var primary = Input.Down( "attack1" );
		var secondary = Input.Down( "attack2" );
		var ready = armed;
		armed = !primary && !secondary;
		if ( !ready || primary == secondary || !Input.Pressed( primary ? "attack1" : "attack2" ) ) return;
		turningUntil = Time.NowDouble + 0.24;
		Turn( primary );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Turn( bool locked )
	{
		var caller = Rpc.Caller;
		if ( !Networking.IsHost || caller is null || Network.Owner != caller || !Active ) return;
		var asked = AccessGameItems.Allows( "keys" );
		var allowed = asked && AccessKeyHooks.State().Turn( this, caller, locked );
		if ( Network.Owner == caller ) Result( locked, allowed, asked && !allowed && AccessKeyHooks.State().Host?.Already() == true );
	}

	[Rpc.Owner( NetFlags.HostOnly )]
	public void Result( bool locked, bool allowed, bool already )
	{
		if ( !Local() ) return;
		if ( already )
		{
			Notices.AddNotice( locked ? "lock" : "lock_open", Color.White, locked ?
				AccessDisplay.Phrase( "#access.access.alreadylocked", "Already locked" ) :
				AccessDisplay.Phrase( "#access.access.alreadyunlocked", "Already unlocked" ), 2 );
			return;
		}
		var text = !allowed ? AccessDisplay.Phrase( "#access.access.denied", "Access denied" ) :
			locked ? AccessDisplay.Phrase( "#access.access.locked", "Door locked" ) :
			AccessDisplay.Phrase( "#access.access.unlocked", "Door unlocked" );
		Notices.AddNotice( !allowed ? "block" : locked ? "lock" : "lock_open", allowed ? Color.Green : Color.Red, text, 2 );
	}

	void ClearView()
	{
		viewFob.Reset();
		viewSpare.Reset();
		grip.Clear();
		rig = null;
		driver = null;
		arms = null;
		item = null;
	}

	protected override void OnPreRender()
	{
		var camera = Scene.Camera;
		if ( !camera.IsValid() ) return;
		worldFob.Update( WorldModel );
		worldSpare.Update( WorldModel );
		if ( !Local() || !ViewModel.IsValid() )
		{
			if ( rig is not null ) ClearView();
			return;
		}
		AccessViewArms.Animate( ViewModel );
		if ( rig != ViewModel )
		{
			ClearView();
			rig = ViewModel;
			foreach ( var part in rig.GetAllObjects( true ) )
			{
				if ( part.Name == "access_grip_driver" ) driver = part.GetComponent<SkinnedModelRenderer>( true );
				if ( part.Name == "access_grip_arms" ) arms = part.GetComponent<SkinnedModelRenderer>( true );
				if ( part.Name == "access_grip_item" ) item = part.GetComponent<ModelRenderer>( true );
			}
		}
		var visible = driver.IsValid() && driver.Active && arms.IsValid() && item.IsValid() &&
			!camera.RenderExcludeTags.Has( "firstperson" );
		if ( arms.IsValid() && arms.Enabled != visible ) arms.Enabled = visible;
		if ( !visible )
		{
			if ( item.IsValid() ) item.GameObject.Enabled = false;
			viewFob.Reset();
			viewSpare.Reset();
			grip.Clear();
			return;
		}
		grip.DrawKeys( driver, arms, item, Time.NowDouble < turningUntil );
		// Shown once the fingers are on them: in an open hand they would float.
		if ( item.GameObject.Enabled != grip.Ready ) item.GameObject.Enabled = grip.Ready;
		viewFob.Update( rig );
		viewSpare.Update( rig );
	}

	void Stow()
	{
		armed = false;
		turningUntil = 0;
		ClearView();
		worldFob.Reset();
		worldSpare.Reset();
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
