/// <summary>
/// All eight modes must register and remain selectable. Only Blueprint, Stack and Align
/// expose native Tools settings. The five Circuit settings sheets belong to the Circuit tab.
/// </summary>
public static class BuildkitToolsTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var holder = new GameObject( false, "buildkit_test_tools" );
		try
		{
			// SetToolMode enables its GameObject. Keep its parent disabled so selecting modes
			// cannot run player controls or load and save tool preferences.
			var fixture = new GameObject( holder, true, "buildkit_mode_selection" );
			var selector = fixture.AddComponent<Toolgun>( false );

			// Each stable class name resolves, through Sandbox's own lookup, to the right tool.
			var names = new[] { "circuit_wire", "circuit_spawn", "circuit_gate", "circuit_chip", "blueprint", "stack", "align", "circuit_door" };
			var made = new List<ToolMode>();
			foreach ( var name in names )
			{
				var type = Game.TypeLibrary.GetType<ToolMode>( name );
				check.True( type is not null, "the class name " + name + " finds a tool" );
				if ( type is null ) continue;

				var mode = fixture.Components.Create( type, false ) as ToolMode;
				check.True( mode is not null, name + " creates a ToolMode" );
				if ( mode is not null ) made.Add( mode );
			}

			check.True( made.Count == 8, "all eight tools were made" );
			if ( made.Count == 8 )
			{
				check.True( made[0] is CircuitWireTool, "circuit_wire is the wire tool" );
				check.True( made[1] is CircuitSpawnTool, "circuit_spawn is the component tool" );
				check.True( made[2] is CircuitGateTool, "circuit_gate is the gate tool" );
				check.True( made[3] is CircuitChipTool, "circuit_chip is the chip tool" );
				check.True( made[4] is BlueprintTool, "blueprint is Blueprint's tool" );
				check.True( made[5] is StackTool, "stack is Stack's tool" );
				check.True( made[6] is AlignTool, "align is Align's tool" );
				check.True( made[7] is CircuitDoorTool, "circuit_door is the hardware tool" );
				for ( var i = 0; i < names.Length; i++ )
				{
					var item = made[i];
					var native = item is BlueprintTool || item is StackTool || item is AlignTool;
					check.True( item is ICustomSettingsSheet, names[i] + " exposes a custom settings sheet" );
					check.Equal( native, ToolsTab.HasSettings( item ), names[i] + " native Tools settings" );
					selector.SetToolMode( names[i] );
					check.True( selector.GetCurrentMode() == item && item.Enabled && !item.Active &&
						made.Count( mode => mode.Enabled ) == 1, names[i] + " selects exactly its own mode" );
				}

				// And the component and gate tools are unrelated: neither is a subclass of the
				// other. A tool that derives from another tool is left off the gun (it already
				// holds a subclass of it), which is how a gate tool derived from the component tool
				// once made the component tool disappear.
				check.True( !( made[1] is CircuitGateTool ) && !( made[2] is CircuitSpawnTool ), "the component and gate tools are unrelated by inheritance" );
			}

			check.True( Game.TypeLibrary.GetType<ToolMode>( "circuit_inspect" ) is null, "the retired standalone readout mode is no longer registered" );

			check.True( Game.TypeLibrary.GetType<ToolMode>( "circuit_place" ) is null, "no shared placement mode is registered" );

			// The real gun creates hidden modes too. ToolsTab.GetGroups is private, so verify
			// the native list separately in the rendered menu. HasSettings checks only its settings pane.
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
					modes.Count( x => x is CircuitSpawnTool ),
					modes.Count( x => x is CircuitGateTool ),
					modes.Count( x => x is CircuitChipTool ),
					modes.Count( x => x is BlueprintTool ),
					modes.Count( x => x is StackTool ),
					modes.Count( x => x is AlignTool ),
					modes.Count( x => x is CircuitDoorTool )
				};
				check.True( counts.All( x => x == 1 ), "the toolgun holds all eight Buildkit tools once each: " + string.Join( ",", counts ) );
				check.Equal( 5, CircuitTools( modes ), "the gun holds all five Circuit modes once" );
				check.True( modes.Count > counts.Sum() + 1, "beside Sandbox's own tools" );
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

	// Count named modes independently of which menu presents them.
	static int CircuitTools( List<ToolMode> modes )
	{
		var count = 0;
		foreach ( var mode in modes )
			if ( mode is CircuitWireTool || mode is CircuitSpawnTool || mode is CircuitGateTool || mode is CircuitChipTool || mode is CircuitDoorTool ) count++;
		return count;
	}
}
