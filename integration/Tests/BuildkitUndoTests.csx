/// <summary>
/// Tools from all four addons share one player's undo history. A Circuit placement, a Circuit wire, a
/// stack, a Blueprint paste and an Align move are made through each tool's host half, then undone one
/// at a time: each undo takes back exactly its own action (newest first) under its own addon's undo
/// name and leaves every other action's objects alone.
/// </summary>
public static class BuildkitUndoTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( 4 );
		var me = Connection.Local;
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var holder = new GameObject( player.GameObject, true, "buildkit_test_undo_tools" );
		var spawnTool = holder.AddComponent<CircuitSpawnTool>( false );
		var wireTool = holder.AddComponent<CircuitWireTool>( false );
		var stackTool = holder.AddComponent<StackTool>( false );
		var blueprintTool = holder.AddComponent<BlueprintTool>( false );
		var alignTool = holder.AddComponent<AlignTool>( false );
		var listenerObject = new GameObject( true, "buildkit_test_undo_listener" );
		var listener = listenerObject.AddComponent<BuildkitTestListener>();
		try
		{
			// 1. Circuit: place a gate on a surface.
			var surface = rig.Prop( new Vector3( 0f, 0f, -200f ), "bk_undo_surface" );
			surface.Tags.Add( "world" );
			var point = new ToolMode.SelectionPoint { GameObject = surface, LocalTransform = new Transform( Vector3.Zero, Rotation.LookAt( Vector3.Up ) ) };
			spawnTool.Spawn( point, "gate.add", null );
			var placed = listener.Created.ToList();
			rig.Track( placed );
			check.Equal( 1, placed.Count, "the gate tool placed one object" );

			// 2. Circuit: wire two gates.
			var a = rig.Circuit( "gate.add", new Vector3( 0f, 0f, 0f ), "bk_undo_a" );
			var b = rig.Circuit( "gate.negate", new Vector3( 60f, 0f, 0f ), "bk_undo_b" );
			wireTool.Link( a, "Out", b, "A", 1 );
			var wireLink = b.WireInto( "A" )?.Link;
			check.True( wireLink.IsValid(), "the wire tool wired the gates" );
			var wireObjects = listener.Created.ToList();
			check.Equal( 2, wireObjects.Count, "the wire made its link pair" );

			// 3. Stack: two copies of a prop.
			var stackSource = rig.Prop( new Vector3( 0f, 200f, 0f ), "bk_undo_stack" );
			check.True( stackTool.Act( me, stackSource, new StackRequest { Count = 2 } ) is null, "the stack is queued" );
			var job = StackServerHost.State().For( me ).Active;
			check.True( job is not null, "the stack runs" );
			for ( var i = 0; i < 20 && job is not null && !job.Done; i++ ) StackServerHost.Tick();
			var stacked = job?.Copies().ToList() ?? new List<GameObject>();
			rig.Track( stacked );
			check.Equal( 2, stacked.Count, "the stack placed two copies" );

			// 4. Blueprint: paste a copy of a prop at its original position.
			var original = rig.Prop( new Vector3( 0f, 400f, 0f ), "bk_undo_blueprint" );
			check.True( rig.Copy( original ) is not null, "the prop copies: " + rig.LastReason );
			blueprintTool.RequestPaste( default, 0f, true, true, true );
			var paste = BlueprintCallers.For( me )?.Job;
			check.True( paste is not null, "the paste is queued" );
			paste?.RunToEnd();
			var pasted = paste?.Roots.ToList() ?? new List<GameObject>();
			rig.Track( pasted );
			check.Equal( 1, pasted.Count, "the paste made one prop" );

			// 5. Align: move the original Blueprint prop up 100 units.
			var alignStart = original.WorldPosition;
			var set = alignTool.Constructs;
			set.Clear();
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, original, original.WorldPosition, Vector3.Zero ) );
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, null, original.WorldPosition + Vector3.Up * 100f, Vector3.Zero ) );
			check.Equal( null, alignTool.RunAction( me, new AlignActionRequest { Mode = AlignActionMode.MoveToPoint, Target = original, Constructs = set } ), "Align moves the prop" );
			check.Near( alignStart + Vector3.Up * 100f, original.WorldPosition, 0.01f, "the prop moved" );

			var everything = new List<GameObject>();
			everything.AddRange( placed );
			everything.AddRange( wireObjects );
			everything.AddRange( stacked );
			everything.AddRange( pasted );
			var undos = listener.Undos;

			// Undo the Align move: the prop goes back, nothing is removed.
			Player.RunUndo( me );
			check.Equal( undos + 1, listener.Undos, "one undo ran" );
			check.Equal( "#align.undo.move", listener.UndoName, "it was Align's entry" );
			check.Near( alignStart, original.WorldPosition, 0.01f, "the moved prop is back" );
			check.True( BuildkitRig.AllThere( everything ), "no other action's objects went" );

			// Undo the paste: only the pasted prop goes.
			Player.RunUndo( me );
			check.Equal( "#blueprint.undo.paste", listener.UndoName, "the next is Blueprint's paste" );
			check.True( BuildkitRig.AllGone( pasted ), "the pasted prop is removed" );
			check.True( listener.Undone.Count == pasted.Count && pasted.All( x => listener.Undone.Contains( x ) ), "the entry held exactly the paste" );
			check.True( original.IsValid() && BuildkitRig.AllThere( placed.Concat( wireObjects ).Concat( stacked ) ), "everything else stays" );

			// Undo the stack: both copies go, the source stays.
			Player.RunUndo( me );
			check.Equal( "#stack.undo", listener.UndoName, "the next is Stack's" );
			check.True( BuildkitRig.AllGone( stacked ), "both stacked copies are removed" );
			check.True( listener.Undone.Count == stacked.Count && stacked.All( x => listener.Undone.Contains( x ) ), "the entry held exactly the copies" );
			check.True( stackSource.IsValid() && !stackSource.IsDestroyed, "the stacked prop stays" );
			check.True( BuildkitRig.AllThere( placed.Concat( wireObjects ) ), "the Circuit actions stay" );

			// Undo the wire: its link pair goes, the gates stay, the wire is dead. The entry holds only the
			// target end; the source end goes because the pair is tied both ways (the target end's
			// ManualLink.OnDestroy takes it). Check the tie before the undo, while both ends are whole.
			var sourceEnd = wireObjects.FirstOrDefault( x => x != wireLink );
			var targetPair = wireLink.Components.Get<ManualLink>( FindMode.EverythingInSelf );
			var sourcePair = sourceEnd?.Components.Get<ManualLink>( FindMode.EverythingInSelf );
			check.True( sourceEnd is not null && sourceEnd.Root == a.GameObject, "the wire's other end is the source gate's own link" );
			check.True( targetPair?.Body == sourceEnd && sourcePair?.Body == wireLink, "the two ends are tied to each other" );
			Player.RunUndo( me );
			check.Equal( "#circuit.undo.wire", listener.UndoName, "the next is Circuit's wire" );
			// The undo destroys the target end; the source end goes with it when the frame ends
			// (ManualLink.OnDestroy), which a test running in one frame can't wait for.
			check.True( listener.Undone.Count == 1 && listener.Undone[0] == wireLink, "the entry held exactly the wire's link" );
			check.True( wireLink.IsDestroyed, "the wire's link is removed" );
			check.True( !listener.Undone.Contains( sourceEnd ), "the source end isn't in the entry; it goes through the tie" );
			check.True( a.IsValid() && b.IsValid(), "the wired gates stay" );
			check.True( BuildkitRig.AllThere( placed ), "the placed gate stays" );

			// Undo the placement: the placed gate goes.
			Player.RunUndo( me );
			check.Equal( CircuitCatalog.Find( "gate.add" ).Title, listener.UndoName, "the last is Circuit's placement" );
			check.True( BuildkitRig.AllGone( placed ), "the placed gate is removed" );
			check.Equal( undos + 5, listener.Undos, "five actions, five undos" );
			check.True( original.IsValid() && stackSource.IsValid() && surface.IsValid(), "the props the tools worked on are all still there" );
		}
		finally
		{
			holder.DestroyImmediate();
			listenerObject.DestroyImmediate();
			rig.Clean();
		}

		return check.Result();
	}
}
