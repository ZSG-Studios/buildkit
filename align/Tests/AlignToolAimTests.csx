/// <summary>
/// What the tool shows before a click: the crosshair is red over players (the host refuses to move
/// them) as well as over nothing, and reload only offers "Clear" while there is something to clear.
/// </summary>
public static class AlignToolAimTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var holder = new GameObject( player.GameObject, true, "align_test_aim" );
		var tool = holder.AddComponent<AlignTool>( false );
		try
		{
			// The crosshair.
			var box = scene.Box( new Vector3( 0, 400, 0 ) );
			check.True( AlignTool.CanAim( new ToolMode.SelectionPoint { GameObject = box }, Connection.Local ), "valid over a prop" );
			check.True( !AlignTool.CanAim( new ToolMode.SelectionPoint { GameObject = player.GameObject }, Connection.Local ), "red over the local player" );

			var other = scene.Box( new Vector3( 0, -400, 0 ) );
			other.Tags.Add( "player" );
			check.True( !AlignTool.CanAim( new ToolMode.SelectionPoint { GameObject = other }, Connection.Local ), "red over anything tagged player" );
			check.True( !AlignTool.CanAim( new ToolMode.SelectionPoint(), Connection.Local ), "red over nothing" );

			// The reload hint.
			check.True( !tool.HasConstructs, "a new tool has nothing to clear" );
			check.Equal( null, tool.ClearHint(), "no reload hint with nothing to clear" );

			tool.Constructs.AddPending( AlignPickMode.Midpoint, AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.Midpoint, null, Vector3.One, Vector3.Zero ) );
			check.True( tool.HasConstructs, "a pending click counts" );
			check.Equal( "#align.hint.clear", tool.ClearHint(), "reload offers Clear for a pending click" );

			tool.Constructs.Clear();
			AlignTestScene.Add( tool.Constructs, AlignConstructKind.Point, Vector3.Zero, Vector3.Zero );
			check.Equal( "#align.hint.clear", tool.ClearHint(), "reload offers Clear for a construct" );

			tool.Constructs.Clear();
			check.Equal( null, tool.ClearHint(), "and stops offering it once cleared" );
		}
		finally
		{
			holder.DestroyImmediate();
			scene.Clean();
		}

		return check.Result();
	}
}
