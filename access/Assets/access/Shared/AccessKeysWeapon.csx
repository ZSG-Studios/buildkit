using Sandbox.UI;

/// <summary>Only the host selects a door and authorizes the requested lock state.</summary>
public sealed class AccessKeyHooks
{
	static readonly AccessKeyHooks hooks = new();
	public static AccessKeyHooks State() => hooks;
	public System.Func<BaseSandboxWeapon, Connection, bool, bool> Turn { get; set; }
}

[Title( "#access.weapon.keys.name" )]
[Description( "#access.weapon.keys.description" )]
[Icon( "key" )]
public sealed class AccessKeysWeapon : BaseSandboxWeapon
{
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
		var allowed = AccessGameItems.Allows( "keys" ) && AccessKeyHooks.State().Turn?.Invoke( this, caller, locked ) == true;
		if ( Network.Owner == caller ) Result( locked, allowed );
	}

	[Rpc.Owner( NetFlags.HostOnly )]
	public void Result( bool locked, bool allowed )
	{
		if ( !Local() ) return;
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
		if ( item.IsValid() && item.GameObject.Enabled != visible ) item.GameObject.Enabled = visible;
		if ( !visible )
		{
			viewFob.Reset();
			viewSpare.Reset();
			grip.Clear();
			return;
		}
		grip.DrawKeys( driver, arms, item, Time.NowDouble < turningUntil );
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

	protected override void OnHolstered()
	{
		Stow();
		base.OnHolstered();
	}

	protected override void OnDisabled()
	{
		Stow();
		base.OnDisabled();
	}
}
