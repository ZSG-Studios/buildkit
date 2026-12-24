using Sandbox.UI;

/// <summary>The host side of the Access hold. An object, not a delegate: a script reload moves it to the
/// rebuilt code, but drops a stored delegate.</summary>
public class AccessStepApi
{
	public virtual float Step( BaseSandboxWeapon weapon, Connection caller, bool held ) => -1f;
}

/// <summary>Installed by the server. Only the host resolves the door and controls elapsed time.</summary>
public sealed class AccessHooks
{
	static readonly AccessHooks hooks = new();
	public static AccessHooks State() => hooks;
	/// <summary>The host side, or null on a client.</summary>
	public AccessStepApi Host { get; set; }
	public float Step( BaseSandboxWeapon weapon, Connection caller, bool held ) =>
		Host is null ? -1f : Host.Step( weapon, caller, held );
}

/// <summary>Local Hackpad cues. Only a matching host reply can advance the meter or finish it.</summary>
public sealed class AccessHackFeedback
{
	int quarter;
	bool listening;
	double nextCue;
	double nextFailure;
	SoundHandle tone;

	public void Begin()
	{
		Stop();
		listening = true;
		quarter = -1;
	}

	public void Stop()
	{
		listening = false;
		if ( tone is not null ) tone.Stop();
		tone = null;
	}

	// Zero is silent. Skip missed thresholds instead of playing catch-up sounds.
	public float Cue( float value, double now )
	{
		if ( !listening || !float.IsFinite( value ) || value > 1f || value == 0f ) return 0f;
		var terminal = value < 0f || value == 1f;
		if ( terminal ) listening = false;
		else
		{
			var stage = (int)(value * 4f);
			if ( stage <= quarter ) return 0f;
			quarter = stage;
		}
		if ( !terminal && now < nextCue ) return 0f;
		if ( value < 0f && now < nextFailure ) return 0f;
		if ( value < 0f ) nextFailure = now + 0.75;
		nextCue = now + 0.35;
		if ( terminal ) return value == 1f ? 1.5f : 0.7f;
		return 0.9f + quarter * 0.12f;
	}

	public void Play( float value )
	{
		var pitch = Cue( value, Time.NowDouble );
		if ( pitch == 0f ) return;
		var path = value < 0f ? "sounds/ui/ui.undo.sound" :
			value == 1f ? "sounds/ui/ui.spawn.sound" : "sounds/ui/ui.select.sound";
		if ( !FileSystem.Mounted.FileExists( path + "_c" ) && !FileSystem.Mounted.FileExists( path ) ) return;
		if ( tone is not null ) tone.Stop();
		tone = global::Sandbox.Sound.Play( path );
		if ( tone is null ) return;
		tone.Volume = 0.22f;
		tone.Pitch = pitch;
	}
}

/// <summary>Require an observed up state before each press, including after equipping.</summary>
public sealed class AccessPressLatch
{
	bool armed;
	public Guid Current { get; private set; }

	public bool Start( bool pressed )
	{
		// A held button can report Pressed repeatedly. Consume the down edge even
		// if it arrived without Pressed, so a later repeat cannot start a gesture.
		var start = armed && pressed && Current == Guid.Empty;
		armed = false;
		if ( start ) Current = Guid.NewGuid();
		return start;
	}

	public Guid End( bool up )
	{
		var id = Current;
		Current = Guid.Empty;
		armed = up;
		return id;
	}

	public bool Accepts( Guid id ) => id != Guid.Empty && id == Current;
}

/// <summary>The first-person arms of every Access item are the crowbar's. A released Sandbox Extender reads
/// Sandbox's files itself and our prefabs' graph path finds nothing there, so the arms would rest below the view;
/// Sandbox's own crowbar carries the graph that game made.</summary>
public static class AccessViewArms
{
	public static void Animate( GameObject model )
	{
		if ( !model.IsValid() ) return;
		var arms = model.GetComponentInChildren<SkinnedModelRenderer>( true );
		if ( !arms.IsValid() || arms.Animation.Graph is not null ) return;
		var crowbar = GameObject.GetPrefab( "weapons/crowbar/crowbar_vm.prefab" )?.GetComponentInChildren<SkinnedModelRenderer>( true );
		if ( crowbar.IsValid() && crowbar.Animation.Graph is not null ) arms.Animation.Graph = crowbar.Animation.Graph;
	}
}

/// <summary>One local input gesture and one independent host admission per weapon instance.</summary>
public sealed class AccessGesture
{
	static bool Available( BaseSandboxWeapon weapon ) =>
		weapon is AccessLockpickWeapon ? AccessGameItems.Allows( "lockpick" ) :
		weapon is AccessHackpadWeapon && AccessGameItems.Allows( "hackpad" );

	static readonly Color Denied = "#e53";
	readonly AccessGrip grip = new();
	readonly AccessPadScreen screen = new();
	double showCompleteUntil;
	AccessHackFeedback feedback;
	bool posing;
	AccessDisplay display;
	GameObject rig;
	SkinnedModelRenderer driver;
	SkinnedModelRenderer arms;
	ModelRenderer item;
	double lastInput;
	readonly AccessPressLatch press = new();
	Guid gesture => press.Current;
	Guid admitted;
	Guid finished;
	Connection owner;
	double next;
	int percent;

	void Begin( BaseSandboxWeapon weapon )
	{
		showCompleteUntil = 0;
		if ( weapon is AccessHackpadWeapon )
		{
			feedback ??= new AccessHackFeedback();
			feedback.Begin();
		}
		percent = 0;
		next = 0;
	}

	public void Control( BaseSandboxWeapon weapon, System.Action<Guid, bool> send )
	{
		if ( !LocalPlayer( weapon ).IsValid() ) return;
		lastInput = Time.NowDouble;
		var down = Input.Down( "attack1" );
		var blocked = !Available( weapon ) || Input.Down( "reload" ) || Game.IsMainMenuVisible || InspectCursor.IsOpen;
		if ( !down || Input.Released( "attack1" ) || blocked )
		{
			var id = press.End( !down && !blocked );
			if ( id != Guid.Empty ) SendCancel( id, send );
			return;
		}
		if ( press.Start( Input.Pressed( "attack1" ) ) ) Begin( weapon );
		if ( gesture == Guid.Empty ) return;
		var now = Time.NowDouble;
		if ( now < next ) return;
		next = now + 0.1;
		send( gesture, true );
	}

	public void Cancel( System.Action<Guid, bool> send )
	{
		SendCancel( press.End( false ), send );
	}

	void SendCancel( Guid id, System.Action<Guid, bool> send )
	{
		feedback?.Stop();
		percent = 0;
		if ( id != Guid.Empty ) send( id, false );
	}

	void ClearHost( BaseSandboxWeapon weapon )
	{
		var caller = owner;
		if ( admitted != Guid.Empty ) finished = admitted;
		owner = null;
		admitted = Guid.Empty;
		var host = AccessHooks.State();
		if ( caller is not null ) host.Step( weapon, caller, false );
	}

	public void Disable( BaseSandboxWeapon weapon, System.Action<Guid, bool> send )
	{
		Cancel( send );
		if ( Networking.IsHost ) ClearHost( weapon );
		ReleaseVisuals();
	}

	// The nonce correlates progress only. No target, progress or unlock decision comes from the client.
	public float Advance( BaseSandboxWeapon weapon, Connection caller, Guid id, bool held )
	{
		if ( !Networking.IsHost || caller is null || id == Guid.Empty ) return -1f;
		if ( id == finished ) return 0f;
		if ( !held )
		{
			if ( owner == caller && admitted == id ) ClearHost( weapon );
			return 0f;
		}
		var host = AccessHooks.State();
		if ( !Available( weapon ) || !weapon.Active || weapon.Network.Owner != caller || host.Host is null )
		{
			ClearHost( weapon );
			return -1f;
		}
		if ( owner != caller || admitted != id )
		{
			ClearHost( weapon );
			owner = caller;
			admitted = id;
		}
		var value = host.Step( weapon, caller, true );
		if ( !float.IsFinite( value ) || value > 1f ) value = -1f;
		if ( value < 0f || value == 1f ) ClearHost( weapon );
		return value;
	}

	public void Receive( BaseSandboxWeapon weapon, Guid id, float value )
	{
		if ( !press.Accepts( id ) || !weapon.Active || weapon.IsProxy || !Available( weapon ) ) return;
		if ( feedback is not null && LocalPlayer( weapon ).IsValid() ) feedback.Play( value );
		if ( value >= 0f && value < 1f )
		{
			percent = (int)(value * 100f);
			return;
		}
		press.End( false );
		percent = 0;
		var success = value == 1f;
		showCompleteUntil = success ? Time.NowDouble + 0.45 : 0;
		var key = success ? "#access.access.unlocked" : "#access.access.denied";
		Notices.AddNotice( success ? "lock_open" : "block", success ? Color.Green : Denied, AccessDisplay.Phrase( key, success ? "Door unlocked" : "Access denied" ), 2 );
	}

	static Player LocalPlayer( BaseSandboxWeapon weapon )
	{
		if ( !weapon.Active || weapon.IsProxy ) return null;
		var player = weapon.GetComponentInParent<Player>( true );
		return player.IsValid() && player.IsLocalPlayer && player.Health > 0 &&
			player.GetComponent<PlayerInventory>()?.ActiveWeapon == weapon ? player : null;
	}

	void ClearPose()
	{
		if ( !posing ) return;
		posing = false;
		grip.Clear();
	}

	void ReleaseRig()
	{
		screen.Clear();
		ClearPose();
		rig = null;
		driver = null;
		arms = null;
		item = null;
	}

	void ReleaseVisuals()
	{
		showCompleteUntil = 0;
		feedback?.Stop();
		ReleaseRig();
		if ( display is not null && !display.Retired ) display.Delete( true );
		display = null;
	}

	// Cache only this equipped weapon's native clone. The driver can be hidden by
	// the engine, so its separate arms and authored grip must follow visibility.
	bool SyncGrip( GameObject model )
	{
		if ( !model.IsValid() )
		{
			ReleaseRig();
			return false;
		}
		if ( rig != model )
		{
			ReleaseRig();
			rig = model;
			foreach ( var child in model.GetAllObjects( true ) )
			{
				if ( child.Name == "access_grip_driver" ) driver = child.GetComponent<SkinnedModelRenderer>( true );
				if ( child.Name == "access_grip_arms" ) arms = child.GetComponent<SkinnedModelRenderer>( true );
				if ( child.Name == "access_grip_item" ) item = child.GetComponent<ModelRenderer>( true );
			}
		}
		var visible = driver.IsValid() && driver.Enabled && arms.IsValid() && item.IsValid();
		if ( arms.IsValid() && arms.Enabled != visible ) arms.Enabled = visible;
		if ( item.IsValid() && item.Enabled != visible ) item.Enabled = visible;
		return visible && driver.Active && arms.Active && item.Active;
	}

	// Sandbox owns the hand rig, held model and camera effects through ViewModelPrefab.
	public void Draw( BaseSandboxWeapon weapon, GameObject model, bool electronic, System.Action<Guid, bool> send )
	{
		var player = LocalPlayer( weapon );
		if ( player.IsValid() ) AccessViewArms.Animate( model );
		if ( !player.IsValid() || !Available( weapon ) )
		{
			if ( gesture != Guid.Empty ) Cancel( send );
			else press.End( false );
			if ( posing || rig is not null || display is not null ) ReleaseVisuals();
			return;
		}
		if ( display is null || display.Retired )
		{
			var hud = Notices.Current?.Panel?.Parent;
			if ( hud is not null ) display = hud.AddChild<AccessDisplay>();
		}

		var now = Time.NowDouble;
		if ( gesture != Guid.Empty && now - lastInput > 0.4 ) Cancel( send );
		var progress = gesture != Guid.Empty ? percent : now < showCompleteUntil ? 100 : -1;
		display?.ShowProgress( electronic, progress );
		var visible = SyncGrip( model );
		// Respect the native third-person and photo-mode exclusions. A released
		// gesture still draws the resting hand so the grip can ease back to idle.
		var camera = weapon.Scene.Camera;
		if ( visible && camera.IsValid() && !camera.RenderExcludeTags.Has( "firstperson" ) )
		{
			posing = true;
			grip.Draw( driver, arms, item, electronic, gesture != Guid.Empty, percent );
			if ( electronic )
				screen.Draw( item, progress );
		}
		else
		{
			screen.Clear();
			ClearPose();
		}
	}
}

/// <summary>Local instrument lights parented to the first-person Hackpad glass.</summary>
public sealed class AccessPadScreen
{
	GameObject track;
	GameObject fill;
	GameObject scan;
	const float face = -1f;
	int last = -1;

	public static float Fraction( int value ) => Math.Clamp( value, 0, 100 ) * 0.01f;

	void Strip( GameObject part, float depth, float x, float y, float width, float height )
	{
		if ( width > 0 )
		{
			part.LocalScale = new Vector3( 0.012f, width, height ) / Model.Cube.Bounds.Size;
			part.LocalPosition = new Vector3( face * depth, face * x, y );
		}
		part.Enabled = width > 0;
	}

	public void Draw( ModelRenderer item, int value )
	{
		if ( value == last ) return;
		if ( value < 0 )
		{
			if ( track.IsValid() ) track.Enabled = false;
			if ( fill.IsValid() ) fill.Enabled = false;
			if ( scan.IsValid() ) scan.Enabled = false;
			last = -1;
			return;
		}
		if ( !track.IsValid() || !fill.IsValid() || !scan.IsValid() )
		{
			Clear();
			// The authored front of the terminal is local -X. All three overlay
			// renderers follow its viewmodel without changing world geometry.

			foreach ( var child in item.GameObject.Children )
			{
				if ( child.Name == "access_track" ) track = child;
				if ( child.Name == "access_charge" ) fill = child;
				if ( child.Name == "access_scan" ) scan = child;
			}
			if ( !track.IsValid() || !fill.IsValid() || !scan.IsValid() ) return;
		}
		var fraction = Fraction( value );
		// Cover the printed battery strip and sweep upward across the padlock as receipts arrive.
		Strip( track, 0.6f, 0, -0.15f, 3.27f, 0.32f );
		Strip( fill, 0.625f, 1.55f * (fraction - 1f), -0.15f, 3.1f * fraction, 0.21f );
		Strip( scan, 0.665f, 0, 0.12f + fraction * 1.69f, 3.14f, 0.052f );
		last = value;
	}

	public void Clear()
	{
		if ( track.IsValid() ) track.Enabled = false;
		if ( fill.IsValid() ) fill.Enabled = false;
		if ( scan.IsValid() ) scan.Enabled = false;
		track = fill = scan = null;
		last = -1;
	}
}

public sealed class AccessDisplay : Panel
{
	readonly Label label;
	readonly Label percent;
	readonly Label cancel;
	readonly InputHint key;
	readonly Panel track;
	readonly Panel fill;
	public bool MeterVisible() => track.Style.Display == DisplayMode.Flex;
	int shown = -2;
	bool hacking;
	string caption;
	public bool Retired { get; private set; }

	public static string Phrase( string key, string fallback )
	{
		var probe = new Label();
		try
		{
			probe.Text = key;
			var text = probe.Text;
			return string.IsNullOrEmpty( text ) || text == key || text == key.Substring( 1 ) ? fallback : text;
		}
		finally { probe.Delete( true ); }
	}

	public AccessDisplay()
	{
		StyleSheet.Parse( @"
			AccessDisplay { position: absolute; left: 0; right: 0; bottom: 23%; flex-direction: column; align-items: center; pointer-events: none; }
			AccessDisplay .instrument { width: 320px; max-width: 90%; padding: 10px 14px; background-color: #10212af5; border-radius: 6px; flex-direction: column; font-family: Poppins; font-weight: 600; color: #f0f8fa; }
			AccessDisplay .readout { width: 100%; align-items: center; justify-content: center; }
			AccessDisplay .action-key { height: 22px; max-width: 32%; margin-right: 8px; flex-shrink: 0; }
			AccessDisplay .operation { font-size: 16px; min-width: 0; flex-shrink: 1; white-space: normal; text-align: center; }
			AccessDisplay .percent { flex-shrink: 0; min-width: 40px; margin-left: 8px; text-align: right; color: #86eada; font-size: 17px; }
			AccessDisplay .signal-track { width: 100%; height: 10px; padding: 2px; margin-top: 7px; background-color: #071117; border-radius: 3px; }
			AccessDisplay .signal-fill { height: 100%; background-color: #58f5db; border-radius: 2px; }
			AccessDisplay .cancel-hint { width: 100%; margin-top: 8px; white-space: normal; font-size: 14px; color: #dae7ec; text-align: center; }
		" );
		var instrument = AddChild<Panel>( "instrument" );
		var row = instrument.AddChild<Panel>( "readout" );
		key = row.AddChild<InputHint>( "action-key" );
		key.Action = "attack1";
		label = row.AddChild<Label>( "operation" );
		percent = row.AddChild<Label>( "percent" );
		track = instrument.AddChild<Panel>( "signal-track" );
		fill = track.AddChild<Panel>( "signal-fill" );
		cancel = instrument.AddChild<Label>( "cancel-hint" );
		cancel.Text = Phrase( "#access.access.cancel", "Release to cancel" );
		track.Style.Display = DisplayMode.None;
		percent.Style.Display = DisplayMode.None;
		cancel.Style.Display = DisplayMode.None;
	}

	public void ShowProgress( bool electronic, int value )
	{
		if ( Retired || (shown == value && hacking == electronic) ) return;
		if ( caption == null || hacking != electronic )
			caption = electronic ? Phrase( "#access.access.hack", "Hold to hack" ) : Phrase( "#access.access.pick", "Hold to pick" );
		hacking = electronic;
		shown = value;
		var active = value >= 0 && value < 100;
		track.Style.Display = value >= 0 ? DisplayMode.Flex : DisplayMode.None;
		percent.Style.Display = active ? DisplayMode.Flex : DisplayMode.None;
		cancel.Style.Display = active ? DisplayMode.Flex : DisplayMode.None;
		key.Style.Display = value == 100 ? DisplayMode.None : DisplayMode.Flex;
		if ( value >= 0 ) fill.Style.Width = Length.Percent( Math.Clamp( value, 0, 100 ) );
		label.Text = value == 100 ? Phrase( "#access.access.unlocked", "Door unlocked" ) : caption;
		percent.Text = active ? $"{value}%" : "";
	}

	public override void OnDeleted()
	{
		Retired = true;
		base.OnDeleted();
	}
}

[Title( "#access.weapon.lockpick.name" )]
[Description( "#access.weapon.lockpick.description" )]
[Icon( "key" )]
public sealed class AccessLockpickWeapon : BaseSandboxWeapon
{
	readonly AccessGesture hold = new();
	[Property] public Sandbox.Animation.Graph HoldGraph { get; set; }
	readonly AccessHandPose pose = new();
	public AccessLockpickWeapon() { UsesAmmo = false; }
	protected override bool OnAdding( Sandbox.BaseInventoryComponent inventory ) =>
		AccessGameItems.Allows( "lockpick" ) && base.OnAdding( inventory );
	protected override bool OnCanPickup( Sandbox.BaseInventoryComponent inventory ) =>
		AccessGameItems.Allows( "lockpick" ) && base.OnCanPickup( inventory );
	protected override bool OnCanSwitchTo() => AccessGameItems.Allows( "lockpick" ) && base.OnCanSwitchTo();
	public override bool CanControl( Player player ) => AccessGameItems.Allows( "lockpick" ) && base.CanControl( player );

	void Send( Guid id, bool held ) => Pulse( id, held );
	protected override void OnControl() => hold.Control( this, Send );
	protected override void OnPreRender() => hold.Draw( this, ViewModel, false, Send );

	protected override void UpdateBodyAnimations( SkinnedModelRenderer body )
	{
		base.UpdateBodyAnimations( body );
		if ( IsActive ) pose.Update( body, HoldGraph );
	}

	protected override void OnHolstered()
	{
		pose.Release();
		hold.Disable( this, Send );
		base.OnHolstered();
	}

	protected override void OnDisabled()
	{
		pose.Release();
		hold.Disable( this, Send );
		base.OnDisabled();
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Pulse( Guid id, bool held )
	{
		var value = hold.Advance( this, Rpc.Caller, id, held );
		if ( held ) Progress( id, value );
	}

	[Rpc.Owner( NetFlags.HostOnly )]
	public void Progress( Guid id, float value ) => hold.Receive( this, id, value );
}

[Title( "#access.weapon.hackpad.name" )]
[Description( "#access.weapon.hackpad.description" )]
[Icon( "dialpad" )]
public sealed class AccessHackpadWeapon : BaseSandboxWeapon
{
	readonly AccessGesture hold = new();
	[Property] public Sandbox.Animation.Graph HoldGraph { get; set; }
	readonly AccessHandPose pose = new();
	public AccessHackpadWeapon() { UsesAmmo = false; }
	protected override bool OnAdding( Sandbox.BaseInventoryComponent inventory ) =>
		AccessGameItems.Allows( "hackpad" ) && base.OnAdding( inventory );
	protected override bool OnCanPickup( Sandbox.BaseInventoryComponent inventory ) =>
		AccessGameItems.Allows( "hackpad" ) && base.OnCanPickup( inventory );
	protected override bool OnCanSwitchTo() => AccessGameItems.Allows( "hackpad" ) && base.OnCanSwitchTo();
	public override bool CanControl( Player player ) => AccessGameItems.Allows( "hackpad" ) && base.CanControl( player );

	void Send( Guid id, bool held ) => Pulse( id, held );
	protected override void OnControl() => hold.Control( this, Send );
	protected override void OnPreRender() => hold.Draw( this, ViewModel, true, Send );

	protected override void UpdateBodyAnimations( SkinnedModelRenderer body )
	{
		base.UpdateBodyAnimations( body );
		if ( IsActive ) pose.Update( body, HoldGraph );
	}

	protected override void OnHolstered()
	{
		pose.Release();
		hold.Disable( this, Send );
		base.OnHolstered();
	}

	protected override void OnDisabled()
	{
		pose.Release();
		hold.Disable( this, Send );
		base.OnDisabled();
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Pulse( Guid id, bool held )
	{
		var value = hold.Advance( this, Rpc.Caller, id, held );
		if ( held ) Progress( id, value );
	}

	[Rpc.Owner( NetFlags.HostOnly )]
	public void Progress( Guid id, float value ) => hold.Receive( this, id, value );
}
