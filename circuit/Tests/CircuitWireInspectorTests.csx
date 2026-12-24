using Sandbox.UI;

/// <summary>Drive the mounted Wire picker and editor on an equipped idle Wire tool.</summary>
public sealed class CircuitWireInspectorTests
{
	static readonly CircuitWireInspectorTests fixture = new();
	public static string Advance() => fixture.Next();
	public static string Cleanup() => fixture.Reset();

	CircuitTestRig rig;
	PlayerInventory inventory;
	Toolgun gun;
	BaseCombatWeapon previousWeapon;
	ToolMode previousMode;
	bool wasHolstered;
	CircuitWireTool tool;
	CircuitWireToolSheet sheet;
	Panel body;
	CircuitButton button;
	CircuitComponent sink;
	CircuitWire wire;
	string uuid;
	bool follow;
	int step, frames, readyFrames;
	double deadline;

	string Next()
	{
		var result = "";
		try
		{
			result = Step();
			return result;
		}
		finally
		{
			if ( result != "WAIT" ) Cleanup();
		}
	}

	string Reset()
	{
		body?.Delete( true );
		if ( tool.IsValid() ) tool.FollowAim = follow;
		rig?.Dispose();
		if ( gun.IsValid() && gun.GetCurrentMode() is CircuitWireTool && previousMode.IsValid() &&
			gun.GetCurrentMode() != previousMode )
		{
			// Restore the exact mode instance. Scripted tests cannot read TypeDescription.ClassName.
			gun.GetCurrentMode().Enabled = false;
			previousMode.Enabled = true;
		}
		if ( inventory.IsValid() && inventory.ActiveWeapon == gun && previousWeapon.IsValid() && previousWeapon != gun )
			inventory.SwitchWeapon( previousWeapon );
		else if ( inventory.IsValid() && gun.IsValid() && inventory.ActiveWeapon == gun && wasHolstered )
			inventory.SwitchWeapon( gun, true );
		rig = null;
		inventory = null;
		gun = null;
		previousWeapon = null;
		previousMode = null;
		wasHolstered = false;
		tool = null;
		sheet = null;
		body = null;
		button = null;
		sink = null;
		wire = null;
		uuid = null;
		step = frames = readyFrames = 0;
		deadline = 0;
		return "";
	}

	Panel Find( string name ) => sheet.Descendants.FirstOrDefault( child => child.HasClass( name ) );

	string Click( Panel panel, string label )
	{
		if ( panel is null || !panel.IsValid() ) return "FAIL missing " + label;
		panel.CreateEvent( new MousePanelEvent( "onclick", panel, "mouseleft" ) );
		return "WAIT";
	}

	string Step()
	{
		if ( rig is null ) return Start();
		if ( ++frames > 600 || RealTime.Now > deadline ) return $"FAIL inspector timed out at step {step}";
		if ( !tool.IsValid() || !sheet.IsValid() || !button.IsValid() )
			return $"FAIL missing Wire, sheet or button at step {step}";
		if ( !tool.CanInspect( button ) )
			return $"FAIL cannot inspect at {step} active={tool.Active} menu={Game.IsMainMenuVisible} owner={button.Owner == Connection.Local} current={inventory.ActiveWeapon == gun && gun.GetCurrentMode() == tool} gun={gun.Active} player={tool.Player.IsValid()} health={tool.Player.Health} local={tool.Player.IsLocalPlayer} driving={tool.Player.IsDriving} distance={tool.Player.EyeTransform.Position.Distance( button.WorldPosition )} proxy={tool.IsProxy} device={button.Active} matching={tool.Matching} editing={tool.Editing} batch={tool.Batch.Source is not null} connecting={tool.Connecting}";
		if ( button.WireUUID != uuid || sink.WireInto( "A" ) != wire )
			return "FAIL inspector changed the fixture UUID or wire";

		switch ( step )
		{
			case 1:
				if ( tool.SheetPart.IsValid() ) return "FAIL expected no target before opening picker";
				step = 2;
				return Click( Find( "wire-configure" ), "Configure device" );
			case 2:
				var row = sheet.Descendants.FirstOrDefault( child => child.HasClass( "wire-device" ) && child.Tooltip == uuid );
				if ( row is null )
				{
					var more = Find( "wire-more-devices" );
					return more is null ? "WAIT" : Click( more, "More devices" );
				}
				step = 3;
				return Click( row, "exact UUID row" );
			case 3:
				if ( Find( "wire-label" ) is not TextEntry entry || Find( "wire-uuid" ) is not Label id ) return "WAIT";
				if ( id.Text != uuid || !id.Selectable || Find( "wire-uuid-copy" ) is null )
					return "FAIL selected device did not show its read-only UUID and copy action";
				if ( entry.Text != "" || entry.Placeholder != CircuitLabelScreens.DefaultName( button ) )
					return "FAIL an untagged device's field should be empty with its default name as placeholder";
				step = 30;
				return Click( Find( "wire-uuid-copy" ), "Copy ID" );
			case 30:
				// The click must leave the whole ID selected, which is what Ctrl+C would take.
				if ( Find( "copy-text" ) is not TextEntry copy || !copy.HasFocus || copy.GetClipboardValue( false ) != uuid ) return "WAIT";
				copy.Blur();
				if ( Find( "wire-label" ) is not TextEntry named ) return "FAIL label field disappeared after copying";
				named.Text = "#Valve <West>";
				step = 4;
				return Click( Find( "wire-label-save" ), "Save label" );
			case 4:
				if ( button.WireLabel != "Valve West" ) return "WAIT";
				if ( Find( "wire-label" ) is not TextEntry renamed ) return "FAIL label field disappeared after Save";
				renamed.Text = "Valve Two";
				renamed.CreateEvent( new PanelEvent( "onsubmit", renamed ) );
				step = 5;
				return "WAIT";
			case 5:
				if ( button.WireLabel != "Valve Two" ) return "WAIT";
				step = 6;
				return Click( Find( "wire-label-clear" ), "Clear label" );
			case 6:
				if ( button.WireLabel != "" ) return "WAIT";
				var fields = Find( "part-fields" );
				var toggle = fields?.Descendants.OfType<SwitchControl>().FirstOrDefault();
				if ( toggle is null ) return "WAIT";
				if ( button.Toggle || toggle.Value ) return "FAIL Toggle fixture should start off";
				step = 7;
				toggle.CreateEvent( new MousePanelEvent( "onmousedown", toggle, "mouseleft" ) );
				return "WAIT";
			case 7:
				if ( !button.Toggle || tool.Configuring || tool.ConfigureResult != "#circuit.wire.updated" ) return "WAIT";
				step = 8;
				return Click( Find( "wire-back" ), "Back" );
			case 8:
				return Find( "wire-configure" ) is not null && Find( "wire-label-actions" ) is null &&
					button.Toggle && button.WireLabel == "" ? "" : "FAIL Back did not return to the untargeted Wire sheet";
		}
		return "FAIL unexpected inspector step " + step;
	}

	string Start()
	{
		var caller = Connection.Local;
		var player = Player.FindLocalPlayer();
		if ( !Networking.IsHost || caller is null || Connection.All.Count() != 1 || !player.IsValid() )
			return "FAIL Wire inspector requires a disposable solo host";
		if ( inventory is null )
		{
			inventory = player.GetComponent<PlayerInventory>();
			gun = inventory.IsValid() ? inventory.GetWeapon<Toolgun>() : null;
			previousWeapon = inventory.IsValid() ? inventory.ActiveWeapon : null;
			previousMode = gun.IsValid() ? gun.GetCurrentMode() : null;
			if ( !gun.IsValid() || !previousMode.IsValid() )
				return "FAIL existing Toolgun mode required for exact restoration";
			wasHolstered = !previousWeapon.IsValid();
			deadline = RealTime.Now + 5;
			if ( inventory.ActiveWeapon != gun || previousMode is not CircuitWireTool )
				inventory.SetToolMode( "circuit_wire" );
			return "WAIT";
		}
		if ( !inventory.IsValid() || inventory.GameObject != player.GameObject || !gun.IsValid() )
			return "FAIL fixture inventory changed during equip";
		if ( inventory.ActiveWeapon != gun || gun.GetCurrentMode() is not CircuitWireTool active || !active.Active )
			return RealTime.Now < deadline ? "WAIT" : "FAIL Wire did not become the equipped tool";
		// Inventory selection can precede the tool draw and local player becoming ready.
		if ( !gun.Active || !active.Player.IsValid() || !active.Player.IsLocalPlayer || Game.IsMainMenuVisible )
		{
			readyFrames = 0;
			return RealTime.Now < deadline ? "WAIT" : "FAIL Wire was equipped but not ready for inspection";
		}
		if ( ++readyFrames < 3 ) return "WAIT";
		if ( active.IsProxy || active.Pinned.IsValid() || active.Connecting || active.Editing || active.Matching || active.Configuring ||
			active.Batch.Source is not null )
			return "FAIL test requires idle unpinned Wire";

		tool = active;
		follow = tool.FollowAim;
		tool.FollowAim = false;
		rig = new CircuitTestRig();
		var at = player.EyeTransform.Position + Vector3.Up * 240;
		button = (CircuitButton)rig.Spawn( "input.button", at );
		sink = rig.Spawn( "gate.add", at + Vector3.Right * 48 );
		Ownable.Set( button.GameObject, caller );
		Ownable.Set( sink.GameObject, caller );
		if ( rig.Wire( button, "Out", sink, "A" ) is not null ) return "FAIL fixture wire could not be created";
		wire = sink.WireInto( "A" );
		if ( wire is null ) return "FAIL fixture wire was not registered";
		uuid = button.WireUUID;
		var holder = rig.Object( "circuit_wire_inspector_fixture" );
		holder.NetworkMode = NetworkMode.Never;
		holder.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		var screen = holder.AddComponent<ScreenPanel>();
		body = screen.GetPanel().AddChild<Panel>();
		body.Style.Width = Length.Pixels( 325 );
		body.Style.Height = Length.Percent( 100 );
		body.Style.FlexDirection = FlexDirection.Column;
		body.Style.OverflowY = OverflowMode.Scroll;
		tool.BuildSettingsSheet( body );
		sheet = body.Descendants.OfType<CircuitWireToolSheet>().FirstOrDefault();
		if ( !sheet.IsValid() ) return "FAIL missing mounted Wire sheet";
		step = 1;
		deadline = RealTime.Now + 12;
		return "WAIT";
	}
}
