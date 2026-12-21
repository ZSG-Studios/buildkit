/// <summary>Exercise Safeguard's host event boundary using the installed Buildkit modes.
/// The event data is synthetic. No player input or changes to the live listener are needed.</summary>
public static class BuildkitSafeguardTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var scene = Game.ActiveScene;
		var player = Player.FindLocalPlayer();
		var actor = Connection.Local;
		if ( !Networking.IsHost || !player.IsValid() || actor == null ) return "Expected solo host";
		var gun = player.GameObject.Components.Get<Toolgun>( FindMode.EverythingInSelfAndDescendants );
		if ( !gun.IsValid() ) return "Expected the local player's toolgun";
		gun.CreateToolComponents();
		var modes = gun.Components.GetAll<ToolMode>( FindMode.EverythingInSelf ).Where( mode =>
			mode is AlignTool || mode is BlueprintTool || mode is StackTool ||
			mode is CircuitWireTool || mode is CircuitSpawnTool || mode is CircuitGateTool ||
			mode is CircuitChipTool || mode is CircuitDoorTool ).ToList();
		check.Equal( 8, modes.Count, "All eight Buildkit modes" );
		var holder = scene.CreateObject( true );
		var root = scene.CreateObject( true );
		try
		{
			var guard = holder.AddComponent<SafeguardHost>();
			foreach ( var tool in modes )
			{
				var action = new IToolActionEvents.ActionData { Tool = tool, Player = actor, Input = ToolInput.Primary };
				guard.Install( null, null, ( who, mode ) => who == actor && mode == tool );
				guard.OnToolAction( action );
				check.True( !action.Cancelled, "Admit the player's own mode" );
				guard.Install( null, null, ( who, mode ) => false );
				guard.OnToolAction( action );
				check.True( action.Cancelled, "Host veto" );
				guard.Install( null, null, null );
				guard.OnToolAction( action );
				check.True( action.Cancelled, "Respect an earlier veto" );
			}

			var post = new IToolActionEvents.PostActionData
			{
				Player = actor, Tool = modes.First( x => x is StackTool ), Input = ToolInput.Primary,
				CreatedObjects = new List<GameObject> { root }
			};
			guard.OnPostToolAction( post );
			check.True( guard.Owner( root ) == actor && OwnableExtensions.HasAccess( root, actor ), "Post action registers the root" );
			check.True( guard.MarkPaid( root ), "Mark paid" );
			guard.OnPostToolAction( post );
			check.True( !guard.Can( actor, root, SafeguardAction.Duplicate ), "A duplicate notification cannot reset paid state" );
		}
		finally
		{
			root.Destroy();
			holder.Destroy();
		}
		return check.Result();
	}
}
