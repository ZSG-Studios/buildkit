/// <summary>
/// Copy, paste and clear the way a player does them: the equipped Toolgun's Blueprint mode, aimed with
/// the eyes and driven by the attack and reload actions, over real frames.
/// </summary>
public sealed class BlueprintToolInputTests
{
	static readonly BlueprintToolInputTests fixture = new();
	public static string Advance() => fixture.Next();
	public static string Cleanup() => fixture.Reset();

	BuildkitRig rig;
	PlayerInventory inventory;
	Toolgun gun;
	BaseCombatWeapon previousWeapon;
	ToolMode previousMode;
	BlueprintTool tool;
	GameObject source;
	Angles angles;
	bool area;
	int step, frames;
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

	string Step()
	{
		if ( rig is null ) return Start();
		if ( RealTime.Now > deadline ) return "FAIL timed out at step " + step;
		var player = Player.FindLocalPlayer();

		if ( step == 0 )
		{
			if ( inventory.ActiveWeapon != gun || gun.GetCurrentMode() is not BlueprintTool active || !active.Active || ++frames < 3 )
				return "WAIT";
			tool = active;
			area = tool.AreaSelect;
			tool.AreaSelect = false;
			Aim( player );
			return Then();
		}

		// Two frames for physics to take the prop before the crosshair traces it.
		Aim( player );
		if ( step == 1 )
		{
			if ( ++frames < 3 ) return "WAIT";
			Press( "attack2" );
			return Then();
		}

		if ( step == 2 )
		{
			if ( tool.CopyCount != 1 ) return "WAIT";
			Press( "attack1" );
			return Then();
		}

		var session = BlueprintCallers.For( Connection.Local );
		if ( step == 3 )
		{
			var job = session.Job;
			if ( job is null || !job.IsDone ) return "WAIT";
			var roots = job.Roots.Where( x => x.IsValid() && !x.IsDestroyed ).ToList();
			var pasted = roots.Count == 1 && roots[0] != source;
			foreach ( var root in roots ) root.Destroy();
			if ( !pasted ) return "FAIL attack1 pasted " + roots.Count + " roots";
			Press( "reload" );
			return Then();
		}

		if ( tool.CopyText is not null || session.Clip?.Data is not null ) return "WAIT";
		return "";
	}

	string Start()
	{
		var player = Player.FindLocalPlayer();
		if ( !Networking.IsHost || Connection.All.Count() != 1 || !player.IsValid() )
			return "FAIL the tool input test requires a solo host";
		inventory = player.GetComponent<PlayerInventory>();
		if ( !inventory.IsValid() ) return "FAIL the player has no inventory";
		previousWeapon = inventory.ActiveWeapon;
		if ( !inventory.HasWeapon<Toolgun>() ) inventory.Pickup( "weapons/toolgun/toolgun.prefab", false );
		gun = inventory.GetWeapon<Toolgun>();
		if ( !gun.IsValid() ) return "FAIL no Toolgun";
		previousMode = gun.GetCurrentMode();

		angles = player.Controller.EyeAngles;
		rig = new BuildkitRig( -11 );
		source = rig.Prop( Vector3.Zero, "bp_input_prop" );
		source.WorldPosition = player.EyeTransform.Position + Rotation.FromYaw( angles.yaw ).Forward * 120f;
		inventory.SetToolMode( "blueprint" );
		inventory.SwitchWeapon( gun );
		deadline = RealTime.Now + 10;
		return "WAIT";
	}

	string Then()
	{
		step++;
		frames = 0;
		return "WAIT";
	}

	void Aim( Player player ) =>
		player.Controller.EyeAngles = Rotation.LookAt( source.WorldPosition - player.EyeTransform.Position ).Angles();

	// One frame's press, read by the mode's own action dispatch.
	void Press( string action )
	{
		Input.SetAction( action, true );
		tool.OnControl();
		Input.SetAction( action, false );
	}

	string Reset()
	{
		if ( tool.IsValid() ) tool.AreaSelect = area;
		var player = Player.FindLocalPlayer();
		if ( rig is not null && player.IsValid() ) player.Controller.EyeAngles = angles;
		rig?.Clean();
		if ( gun.IsValid() && previousMode.IsValid() && gun.GetCurrentMode() != previousMode )
		{
			gun.GetCurrentMode().Enabled = false;
			previousMode.Enabled = true;
		}
		if ( inventory.IsValid() && previousWeapon.IsValid() && inventory.ActiveWeapon != previousWeapon )
			inventory.SwitchWeapon( previousWeapon );
		rig = null;
		inventory = null;
		gun = null;
		previousWeapon = null;
		previousMode = null;
		tool = null;
		source = null;
		step = frames = 0;
		return "";
	}
}
