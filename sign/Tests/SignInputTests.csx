/// <summary>What the input test keeps between frames.</summary>
public sealed class SignInputState
{
	public int Step;
	public GameObject Wall;
	public SignTool Tool;
	public string Design;
	public List<SignScreen> Before;
	public SignCheck Check;
}

/// <summary>
/// The equipped tool driven by its buttons, on the local player's own aim: primary places,
/// secondary writes onto the aimed screen, reload copies it back. Runs over several frames
/// ("WAIT"), as the tool only takes actions after it has started.
/// </summary>
public static class SignInputTests
{
	static readonly SignInputState state = new();

	public static string Run()
	{
		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() ) return "needs the local player";

		if ( state.Step == 0 ) return Equip( player );

		// Two frames for the mode to start and the wall to be traceable.
		if ( state.Step++ < 3 ) return "WAIT";

		var tool = state.Tool;
		var check = state.Check;
		SignFixture.Reset();

		tool.Store( SignFixture.Design( "Pressed" ) );
		Press( tool, "attack1" );
		var made = SignServerHost.All().Where( x => !state.Before.Contains( x ) ).ToList();
		check.Equal( 1, made.Count, "primary places one screen" );
		if ( made.Count != 1 ) return check.Result();

		tool.Store( SignFixture.Design( "Updated" ) );
		Press( tool, "attack2" );
		check.Equal( "Updated", made[0].Current().Lines[0].Text, "secondary writes onto the aimed screen" );

		tool.Store( SignFixture.Design( "Other" ) );
		Press( tool, "reload" );
		check.Equal( "Updated", tool.Current().Lines[0].Text, "reload copies the screen's settings" );
		return check.Result();
	}

	static string Equip( Player player )
	{
		var inventory = player.GetComponent<PlayerInventory>();
		if ( !inventory.HasWeapon<Toolgun>() ) inventory.Pickup( "weapons/toolgun/toolgun.prefab", false );
		var gun = inventory.GetWeapon<Toolgun>();
		inventory.SwitchWeapon( gun );
		inventory.SetToolMode( "sign" );
		state.Tool = gun.GetCurrentMode() as SignTool;
		if ( !state.Tool.IsValid() ) return "the toolgun did not take the sign mode";

		var eye = player.EyeTransform;
		var wall = new GameObject( false, "sign_test_wall" );
		wall.Tags.Add( "world" );
		wall.WorldPosition = eye.Position + eye.Rotation.Forward * 90f;
		wall.WorldRotation = Rotation.LookAt( -eye.Rotation.Forward, eye.Rotation.Up );
		wall.AddComponent<BoxCollider>().Scale = new Vector3( 4f, 200f, 120f );
		wall.Enabled = true;

		state.Wall = wall;
		state.Design = state.Tool.Design;
		state.Before = SignServerHost.All();
		state.Check = new SignCheck();
		state.Step = 1;
		return "WAIT";
	}

	// One press, seen by exactly this call.
	static void Press( SignTool tool, string action )
	{
		Input.SetAction( action, true );
		try { tool.OnControl(); }
		finally { Input.SetAction( action, false ); }
	}

	public static void Cleanup()
	{
		foreach ( var screen in SignServerHost.All() )
			if ( state.Before is not null && !state.Before.Contains( screen ) ) screen.GameObject.Destroy();
		SignFixture.Destroy( state.Wall );
		if ( state.Tool.IsValid() && state.Design is not null ) state.Tool.Design = state.Design;
		SignFixture.Reset();
		state.Step = 0;
		// Nothing is held between runs: a kept tool keeps its callbacks past a script reload.
		state.Wall = null;
		state.Tool = null;
		state.Design = null;
		state.Before = null;
		state.Check = null;
	}
}
