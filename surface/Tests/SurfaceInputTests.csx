/// <summary>
/// The equipped tool driven by its inputs: primary applies to the aimed prop, secondary picks the look
/// back up, reload restores. The tool registers its inputs the frame after it is equipped, so the
/// runner calls <see cref="Run"/> again while it answers WAIT.
/// </summary>
public static class SurfaceInputTests
{
	sealed class SurfaceInputRig
	{
		public PlayerInventory Inventory;
		public BaseCombatWeapon Original;
		public SurfaceTool Tool;
		public GameObject Prop;
		public int Frames;
	}

	sealed class SurfaceInputHolder
	{
		public SurfaceInputRig Rig;
	}

	static readonly SurfaceInputHolder state = new();

	public static string Run()
	{
		if ( state.Rig is null ) Begin();
		// Equipped, switched on and started: the hint labels only exist once the inputs are registered.
		if ( state.Rig.Tool is null || !state.Rig.Tool.Listening )
		{
			state.Rig.Tool ??= state.Rig.Inventory.GameObject.GetComponentsInChildren<SurfaceTool>( true ).FirstOrDefault();
			return ++state.Rig.Frames < 20 ? "WAIT" : "the Surface tool never registered its inputs";
		}

		var check = new SurfaceCheck();
		var tool = state.Rig.Tool;

		// The prop needs a frame or two in physics before the aim can find it.
		var aimed = tool.TraceSelect().GameObject;
		if ( aimed != state.Rig.Prop && ++state.Rig.Frames < 40 ) return "WAIT";
		check.True( aimed == state.Rig.Prop, $"the aim is on the prop (it is on {( aimed.IsValid() ? aimed.Name : "nothing" )})" );

		tool.ResetSettings();
		tool.Tint = new Color( 1, 0, 0 );
		var pressed = Press( tool, "attack1" );
		var applied = SurfaceServerHost.Look( state.Rig.Prop );
		check.True( applied.Contains( "1,0,0" ), $"primary applies the panel to the aimed prop (look \"{applied}\", valid state {tool.IsValidState}, attack1 {pressed})" );

		tool.ResetSettings();
		Press( tool, "attack2" );
		check.Equal( new Color( 1, 0, 0 ), tool.Tint, "secondary picks the look back up" );
		check.Equal( applied, SurfaceServerHost.Look( state.Rig.Prop ), "picking changes nothing" );

		Press( tool, "reload" );
		check.Equal( "", SurfaceServerHost.Look( state.Rig.Prop ), "reload restores" );
		return check.Result();
	}

	public static void Cleanup()
	{
		if ( state.Rig is null ) return;
		state.Rig.Tool?.ResetSettings();
		SurfaceServerHost.Policy().Reset();
		SurfaceFixture.Destroy( state.Rig.Prop );
		if ( state.Rig.Original.IsValid() ) state.Rig.Inventory.SwitchWeapon( state.Rig.Original );
		state.Rig = null;
	}

	static void Begin()
	{
		SurfaceFixture.Reset();
		var player = Game.ActiveScene.GetAllComponents<Player>().First();
		state.Rig = new SurfaceInputRig { Inventory = player.GetComponent<PlayerInventory>() };
		state.Rig.Original = state.Rig.Inventory.ActiveWeapon;

		// Straight down the aim, near enough that nothing else is hit first.
		state.Rig.Prop = SurfaceFixture.Prop( "surface_test_input" );
		state.Rig.Prop.WorldPosition = player.EyeTransform.ForwardRay.Project( 80f );
		state.Rig.Prop.NetworkSpawn( true, null );
		Ownable.Set( state.Rig.Prop, Connection.Local );

		state.Rig.Inventory.SetToolMode( "surface" );
	}

	// Returns whether the press registered.
	static bool Press( SurfaceTool tool, string action )
	{
		Input.SetAction( action, true );
		var pressed = Input.Pressed( action );
		try { tool.OnControl(); }
		finally { Input.SetAction( action, false ); }
		return pressed;
	}
}
