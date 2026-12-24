/// <summary>
/// The equipped Align tool through its input actions: secondary picks a point on the aimed box, reload
/// clears it, primary snaps the box to the grid. Takes several frames: the runner calls
/// <see cref="Run"/> until it stops returning WAIT, then <see cref="Cleanup"/>.
/// </summary>
public sealed class AlignToolInputTests
{
	static readonly AlignToolInputTests fixture = new();
	public static string Run() => fixture.Step();
	public static string Cleanup() => fixture.Reset();

	AlignCheck check;
	AlignTestScene scene;
	PlayerInventory inventory;
	Toolgun gun;
	BaseCombatWeapon previousWeapon;
	ToolMode previousMode;
	bool wasHolstered;
	AlignTool tool;
	GameObject box;
	AlignPickMode pickMode;
	AlignActionMode action;
	float gridSize;
	int step, readyFrames;
	double deadline;

	string Step()
	{
		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() ) return "needs the local player";

		if ( step == 0 )
		{
			check = new AlignCheck();
			inventory = player.GetComponent<PlayerInventory>();
			gun = inventory.IsValid() ? inventory.GetWeapon<Toolgun>() : null;
			if ( !gun.IsValid() ) return "needs the player's toolgun";
			previousWeapon = inventory.ActiveWeapon;
			wasHolstered = !previousWeapon.IsValid();
			previousMode = gun.GetCurrentMode();
			inventory.SetToolMode( "align" );
			deadline = RealTime.Now + 5;
			step = 1;
			return "WAIT";
		}

		if ( step == 1 )
		{
			tool = gun.GetCurrentMode() as AlignTool;
			// The tool registers its actions when it starts, a frame or more after it is selected.
			if ( inventory.ActiveWeapon != gun || tool is null || !tool.Active || !tool.Player.IsValid() || ++readyFrames < 3 )
				return RealTime.Now < deadline ? "WAIT" : "Align did not become the equipped tool";

			pickMode = tool.PickMode;
			action = tool.Action;
			gridSize = tool.GridSize;
			tool.Constructs.Clear();

			// Off the 8 unit grid, so a snap has to move it.
			var aim = player.EyeTransform.ForwardRay.Project( 100 );
			scene = new AlignTestScene();
			box = scene.Box( new Vector3( OffGrid( aim.x ), OffGrid( aim.y ), OffGrid( aim.z ) ) );
			box.AddComponent<BoxCollider>();
			step = 2;
			return "WAIT";
		}

		var select = tool.TraceSelect();
		check.True( select.IsValid() && select.GameObject == box, $"the crosshair is on the box ({select.GameObject?.Name})" );

		tool.PickMode = AlignPickMode.HitPosition;
		Press( "attack2" );
		check.Equal( 1, tool.Constructs.Count, "secondary picks a point" );
		Press( "reload" );
		check.Equal( 0, tool.Constructs.Count, "reload clears it" );

		tool.Action = AlignActionMode.SnapToGrid;
		tool.GridSize = 8f;
		var from = box.WorldPosition;
		Press( "attack1" );
		var to = box.WorldPosition;
		check.True( from.Distance( to ) > 1f, "primary moves the box" );
		check.True( OnGrid( to.x ) && OnGrid( to.y ) && OnGrid( to.z ), $"onto the grid, got {to}" );
		return check.Result();
	}

	static float OffGrid( float value ) => MathF.Round( value / 8f ) * 8f + 3f;

	static bool OnGrid( float value ) => MathF.Abs( value - MathF.Round( value / 8f ) * 8f ) < 0.01f;

	void Press( string input )
	{
		Input.SetAction( input, true );
		tool.OnControl();
		Input.SetAction( input, false );
	}

	string Reset()
	{
		scene?.Clean();
		if ( tool.IsValid() && step > 1 )
		{
			tool.Constructs.Clear();
			tool.PickMode = pickMode;
			tool.Action = action;
			tool.GridSize = gridSize;
		}
		if ( gun.IsValid() && previousMode.IsValid() && gun.GetCurrentMode() != previousMode )
		{
			if ( gun.GetCurrentMode() is ToolMode current ) current.Enabled = false;
			previousMode.Enabled = true;
		}
		if ( inventory.IsValid() && inventory.ActiveWeapon == gun && previousWeapon.IsValid() && previousWeapon != gun )
			inventory.SwitchWeapon( previousWeapon );
		else if ( inventory.IsValid() && gun.IsValid() && inventory.ActiveWeapon == gun && wasHolstered )
			inventory.SwitchWeapon( gun, true );
		inventory = null;
		gun = null;
		previousWeapon = null;
		previousMode = null;
		wasHolstered = false;
		tool = null;
		box = null;
		scene = null;
		step = readyFrames = 0;
		return "";
	}
}
