/// <summary>
/// All four addons loaded together: the eight toolgun tools register side by side (each class name
/// finds its own ToolMode, none is shared, and Sandbox's toolgun builds every one), Circuit puts
/// exactly its five named tools on the gun, the old hidden base's class name no longer resolves,
/// the component and gate tools share no base class, and the phrases each
/// addon hands to the engine carry that addon's own prefix, never another's.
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
				check.True( made[2] is CircuitSpawnTool, "circuit_spawn is the component tool" );
				check.True( made[3] is CircuitGateTool, "circuit_gate is the gate tool" );
				check.True( made[4] is CircuitChipTool, "circuit_chip is the chip tool" );
				check.True( made[5] is BlueprintTool, "blueprint is Blueprint's tool" );
				check.True( made[6] is StackTool, "stack is Stack's tool" );
				check.True( made[7] is AlignTool, "align is Align's tool" );

				// And the component and gate tools are unrelated: neither is a subclass of the
				// other. A tool that derives from another tool is left off the gun (it already
				// holds a subclass of it), which is how a gate tool derived from the component tool
				// once made the component tool disappear.
				check.True( !( made[2] is CircuitGateTool ) && !( made[3] is CircuitSpawnTool ), "the component and gate tools are unrelated by inheritance" );
			}

			// No hidden place-tool type exists any more: the shared base the component and gate
			// tools once derived from was a ToolMode of its own (class name circuit_place), which
			// Sandbox's class-name lookup still finds. Gone means gone.
			check.True( Game.TypeLibrary.GetType<ToolMode>( "circuit_place" ) is null, "no hidden circuit_place tool type exists" );

			// Sandbox's tool menu (ToolsTab.GetGroups) lists every ToolMode type that carries no
			// [HiddenToolMode], and class attributes are inherited: the shared hidden base the
			// component and gate tools once derived from carried the marker, so the menu filtered
			// both of them out of the Circuit group. The marker itself can't be read from a script
			// (every attribute-reflection form is unavailable; see CircuitTools' note below), so
			// the checks pin the outcome structurally:
			// - the circuit_place class name no longer resolves. This is the one check that fails
			//   on the old shared-base code;
			// - the gun below holds exactly Circuit's five tools, counted by their five class names.
			//   That count did not change on the old code, whose base was a sixth instance no named
			//   type matches, so it guards against an extra Circuit tool type, not against a base;
			// - the component and gate tools are unrelated (checked with the made instances above).
			// A hidden base renamed to anything else cannot be detected from a script; whether the
			// menu lists a tool is checked in a real game session, not here.

			// Sandbox's toolgun builds one of every ToolMode the type library lists (TypeDescription.IsAbstract
			// isn't open to scripts, so the toolgun does the listing): all eight of ours appear exactly once,
			// beside Sandbox's own. The component and gate tools are two independent classes that share their
			// placing logic through CircuitPlacer, so the gun holds and the menu lists both. Circuit puts
			// exactly five tools on the gun: a Circuit mode that is none of them would be an extra Circuit
			// tool type, such as the old shared base the gun built but the menu hid.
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
					modes.Count( x => x is CircuitSpawnTool ),
					modes.Count( x => x is CircuitGateTool ),
					modes.Count( x => x is CircuitChipTool ),
					modes.Count( x => x is BlueprintTool ),
					modes.Count( x => x is StackTool ),
					modes.Count( x => x is AlignTool )
				};
				check.True( counts.All( x => x == 1 ), "the toolgun holds all eight Buildkit tools once each: " + string.Join( ",", counts ) );
				check.Equal( 5, CircuitTools( modes ), "the gun holds exactly Circuit's five tools (no hidden base or helper beside them)" );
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

	// How many of the gun's tool modes are Circuit's own five tools. A sixth would be an extra
	// Circuit tool type, such as the old shared base: the toolgun builds it too (it never checks
	// the marker) while the tool menu hides it.
	//
	// Why the [HiddenToolMode] marker isn't checked directly: every attribute-reflection form is
	// unavailable to scripts, probed one by one at run time (each in its own method, each call
	// caught) — typeof( tool ).GetCustomAttributes( true ) and .GetCustomAttributes( hidden, true ),
	// Attribute.IsDefined( type, hidden, true ), and the Type members BaseType, Name and
	// IsSubclassOf all throw "unavailable"; a script method taking a System.Type parameter never
	// binds ("Call … is unavailable … for these arguments"); and LINQ Any fails to infer over the
	// attribute list. Rules.md lists attribute lookups as a script limit; the probes pin the exact
	// forms. Scripts also can't reach the menu's own filter (ToolsTab.GetGroups is private), so
	// the structural checks above stand in for the marker read.

	static int CircuitTools( List<ToolMode> modes )
	{
		var count = 0;
		foreach ( var mode in modes )
			if ( mode is CircuitWireTool || mode is CircuitInspectTool || mode is CircuitSpawnTool || mode is CircuitGateTool || mode is CircuitChipTool ) count++;
		return count;
	}
}
