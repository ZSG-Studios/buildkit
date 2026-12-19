/// <summary>
/// All four addons loaded together: the eight toolgun tools register side by side (each class name
/// finds its own ToolMode, none is shared, and Sandbox's toolgun builds every one), and the phrases
/// each addon hands to the engine carry that addon's own prefix, never another's.
/// </summary>
public static class BuildkitToolsTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var holder = new GameObject( false, "buildkit_test_tools" );
		try
		{
			// Each stable class name resolves, through Sandbox's own lookup, to the right tool.
			var names = new[] { "circuit_wire", "circuit_inspect", "circuit_spawn", "circuit_gate", "circuit_chip", "blueprint", "stack", "align" };
			var made = new List<ToolMode>();
			foreach ( var name in names )
			{
				var type = Game.TypeLibrary.GetType<ToolMode>( name );
				check.True( type is not null, "the class name " + name + " finds a tool" );
				if ( type is null ) continue;

				var mode = holder.Components.Create( type, false ) as ToolMode;
				check.True( mode is not null, name + " creates a ToolMode" );
				if ( mode is not null ) made.Add( mode );
			}

			check.True( made.Count == 8, "all eight tools were made" );
			if ( made.Count == 8 )
			{
				check.True( made[0] is CircuitWireTool, "circuit_wire is the wire tool" );
				check.True( made[1] is CircuitInspectTool, "circuit_inspect is the inspect tool" );
				check.True( made[2] is CircuitSpawnTool && made[2] is not CircuitGateTool, "circuit_spawn is the component tool" );
				check.True( made[3] is CircuitGateTool, "circuit_gate is the gate tool" );
				check.True( made[4] is CircuitChipTool, "circuit_chip is the chip tool" );
				check.True( made[5] is BlueprintTool, "blueprint is Blueprint's tool" );
				check.True( made[6] is StackTool, "stack is Stack's tool" );
				check.True( made[7] is AlignTool, "align is Align's tool" );
			}

			// Sandbox's toolgun builds one of every ToolMode the type library lists (TypeDescription.IsAbstract
			// isn't open to scripts, so the toolgun does the listing): ours appear at most once each, beside
			// Sandbox's own. Known limit: the toolgun skips a mode when Components.Get( type ) already finds
			// one, and that matches derived types, so when the gate tool (a CircuitSpawnTool) is built first the
			// component tool is left out until the player picks it (SetToolMode then creates it). Whether that
			// happens depends on the type library's order, so the component tool may or may not be there.
			var player = Player.FindLocalPlayer();
			var gun = player.IsValid() ? player.GameObject.Components.Get<Toolgun>( FindMode.EverythingInSelfAndDescendants ) : null;
			check.True( gun is not null, "the local player has a toolgun" );
			if ( gun is not null )
			{
				gun.CreateToolComponents();
				var modes = gun.Components.GetAll<ToolMode>( FindMode.EverythingInSelf ).ToList();
				var counts = new[]
				{
					modes.Count( x => x is CircuitWireTool ),
					modes.Count( x => x is CircuitInspectTool ),
					modes.Count( x => x is CircuitGateTool ),
					modes.Count( x => x is CircuitChipTool ),
					modes.Count( x => x is BlueprintTool ),
					modes.Count( x => x is StackTool ),
					modes.Count( x => x is AlignTool )
				};
				check.True( counts.All( x => x == 1 ), "the toolgun holds the wire, inspect, gate, chip, Blueprint, Stack and Align tools once each: " + string.Join( ",", counts ) );
				var spawnTools = modes.Count( x => x is CircuitSpawnTool && x is not CircuitGateTool );
				check.True( spawnTools <= 1, "the component tool is there at most once" );
				check.True( modes.Count > counts.Sum() + spawnTools, "beside Sandbox's own tools" );
			}

			// Phrases each addon hands to the engine carry its own prefix.
			foreach ( var entry in CircuitCatalog.All() )
				check.True( entry.Title is not null && entry.Title.StartsWith( "#circuit." ), "a Circuit catalogue title is a Circuit phrase: " + entry.Title );
			foreach ( var type in Enum.GetValues<CircuitType>() )
				check.True( CircuitTypes.Phrase( type ).StartsWith( "#circuit." ), "a Circuit type name is a Circuit phrase" );
			foreach ( var direction in Enum.GetValues<StackDirection>() )
				check.True( StackToolText.DirectionHint( direction ).StartsWith( "#stack." ), "a Stack hint is a Stack phrase" );
			check.True( StackToolText.StackHint( 0 ).StartsWith( "#stack." ) && StackToolText.StackHint( 3 ).StartsWith( "#stack." ), "Stack's primary hint is a Stack phrase" );
			foreach ( var mode in Enum.GetValues<AlignActionMode>() )
				check.True( AlignPickRules.ActionHint( mode ).StartsWith( "#align." ), "an Align action hint is an Align phrase" );
			foreach ( var mode in Enum.GetValues<AlignPickMode>() )
				check.True( AlignPickRules.PickHint( mode, 0 ).StartsWith( "#align." ), "an Align pick hint is an Align phrase" );

			// Refusal codes too, from each addon's host hooks with the others loaded.
			var me = Connection.Local;
			var world = new GameObject( true, "buildkit_test_world" );
			world.Tags.Add( "world" );
			try
			{
				var blueprint = BlueprintHost.Hooks().Copy( new BlueprintSelection { Caller = me, Target = world, Point = Vector3.Zero } ).Reason;
				check.True( blueprint is not null && blueprint.StartsWith( "blueprint.refuse." ), "Blueprint refuses with its own code: " + blueprint );
				var stack = StackServerHost.Check( me, world, new StackRequest { Count = 1 }, RealTime.Now )?.Reason;
				check.True( stack is not null && stack.StartsWith( "stack.refuse." ), "Stack refuses with its own code: " + stack );
				var align = AlignHost.Hooks().Act( me, new AlignActionRequest { Mode = AlignActionMode.MoveToPoint, Target = world, Constructs = new AlignConstructSet() } ).Reason;
				check.True( align is not null && align.StartsWith( "align.refuse." ), "Align refuses with its own code: " + align );
				var circuit = CircuitHost.Hooks().Link( new CircuitLinkRequest { Caller = me } ).Reason;
				check.True( circuit is not null && circuit.StartsWith( "circuit.refuse." ), "Circuit refuses with its own code: " + circuit );
			}
			finally
			{
				world.DestroyImmediate();
			}
		}
		finally
		{
			holder.DestroyImmediate();
		}

		return check.Result();
	}
}
