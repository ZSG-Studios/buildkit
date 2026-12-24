/// <summary>
/// The equipped Stack tool through its input actions: secondary changes the direction, reload clears
/// the offset and turn, primary stacks the aimed prop. Takes several frames: the runner calls
/// <see cref="Run"/> until it stops returning WAIT, then <see cref="Cleanup"/>.
/// </summary>
public sealed class StackToolInputTests
{
	static readonly StackToolInputTests fixture = new();
	public static string Run() => fixture.Step();
	public static string Cleanup() => fixture.Reset();

	StackCheck check;
	PlayerInventory inventory;
	Toolgun gun;
	BaseCombatWeapon previousWeapon;
	ToolMode previousMode;
	bool wasHolstered;
	StackTool tool;
	GameObject source;
	List<Prop> before;
	int count;
	StackDirection direction;
	Vector3 offset;
	Angles turn;
	int step, readyFrames;
	double deadline;

	string Step()
	{
		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() ) return "needs the local player";

		if ( step == 0 )
		{
			check = new StackCheck();
			inventory = player.GetComponent<PlayerInventory>();
			gun = inventory.IsValid() ? inventory.GetWeapon<Toolgun>() : null;
			if ( !gun.IsValid() ) return "needs the player's toolgun";
			previousWeapon = inventory.ActiveWeapon;
			wasHolstered = !previousWeapon.IsValid();
			previousMode = gun.GetCurrentMode();
			inventory.SetToolMode( "stack" );
			deadline = RealTime.Now + 5;
			step = 1;
			return "WAIT";
		}

		if ( step == 1 )
		{
			tool = gun.GetCurrentMode() as StackTool;
			// The tool registers its actions when it starts, a frame or more after it is selected.
			if ( inventory.ActiveWeapon != gun || tool is null || !tool.Active || !tool.Player.IsValid() || ++readyFrames < 3 )
				return RealTime.Now < deadline ? "WAIT" : "Stack did not become the equipped tool";

			count = tool.Count;
			direction = tool.Direction;
			offset = tool.Offset;
			turn = tool.Turn;
			source = StackFixture.Prop( player.EyeTransform.ForwardRay.Project( 100 ), Rotation.Identity );
			step = 2;
			return "WAIT";
		}

		if ( step == 2 )
		{
			var select = tool.TraceSelect();
			check.True( select.IsValid() && select.GameObject == source, $"the crosshair is on the prop ({select.GameObject?.Name})" );

			tool.Direction = StackDirection.Up;
			Press( "attack2" );
			check.Equal( StackToolText.Next( StackDirection.Up ), tool.Direction, "secondary takes the next direction" );

			tool.Offset = new Vector3( 1, 2, 3 );
			tool.Turn = new Angles( 0, 45, 0 );
			Press( "reload" );
			check.Equal( Vector3.Zero, tool.Offset, "reload clears the offset" );
			check.Equal( Angles.Zero, tool.Turn, "reload clears the turn" );

			tool.Direction = StackDirection.Up;
			tool.Count = 2;
			before = Game.ActiveScene.GetAllComponents<Prop>().ToList();
			Press( "attack1" );
			deadline = RealTime.Now + 5;
			step = 3;
			return "WAIT";
		}

		var copies = Copies();
		if ( (copies.Count < 2 || tool.Pending > 0) && RealTime.Now < deadline ) return "WAIT";
		check.Equal( 2, copies.Count, "primary stacks two copies" );
		check.True( copies.All( x => x.WorldPosition.z > source.WorldPosition.z + 1 ), "the copies go up" );
		return check.Result();
	}

	void Press( string action )
	{
		Input.SetAction( action, true );
		tool.OnControl();
		Input.SetAction( action, false );
	}

	List<GameObject> Copies() => before is null ? new List<GameObject>()
		: Game.ActiveScene.GetAllComponents<Prop>().Where( x => !before.Contains( x ) ).Select( x => x.GameObject ).ToList();

	string Reset()
	{
		StackFixture.Destroy( Copies() );
		StackFixture.Destroy( source );
		if ( tool.IsValid() && step > 1 )
		{
			tool.Count = count;
			tool.Direction = direction;
			tool.Offset = offset;
			tool.Turn = turn;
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
		source = null;
		before = null;
		step = readyFrames = 0;
		return "";
	}
}
