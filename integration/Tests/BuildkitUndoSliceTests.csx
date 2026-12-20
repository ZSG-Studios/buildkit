/// <summary>
/// One player's undo history over three big actions made through the real tools, undone in the same
/// step: a 200-root Blueprint paste, a 50-copy Stack, and three Circuit wires in one click group.
/// Three <see cref="Player.RunUndo"/> calls reach the next older entry each time (the history never
/// sticks): the paste's and the stack's bundles hand their roots over at once (NotSaved, disabled,
/// pending in their addon's removal queue), and the wire token removes exactly its three wires.
/// Ticking then destroys everything through the removal lanes, each lane within its budget plus one
/// root and at most RemoveObjectsPerTick objects a step, everything gone within the predicted steps,
/// and every queue, ring and pending set ends empty.
/// </summary>
public static class BuildkitUndoSliceTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( 5 );
		var me = Connection.Local;
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var holder = new GameObject( player.GameObject, true, "buildkit_test_slice_tools" );
		var wireTool = holder.AddComponent<CircuitWireTool>( false );
		var stackTool = holder.AddComponent<StackTool>( false );
		var blueprintTool = holder.AddComponent<BlueprintTool>( false );
		var listenerObject = new GameObject( true, "buildkit_test_slice_listener" );
		var listener = listenerObject.AddComponent<BuildkitTestListener>();
		try
		{
			// 1. The paste: 200 bare props in a grid, copied by area and pasted back where they were.
			for ( var x = 0; x < 20; x++ )
			{
				for ( var y = 0; y < 10; y++ ) rig.Prop( new Vector3( x * 80f, y * 80f, 600f ), "bk_slice_prop" );
			}

			var text = rig.CopyArea( new Vector3( 760f, 360f, 600f ), 2000f, true );
			check.True( text is not null, "the 200-prop area copies: " + rig.LastReason );
			check.Equal( 200, rig.LastCount, "the copy holds all 200 props" );
			if ( text is null ) return check.Result();

			blueprintTool.RequestPaste( default, 0f, true, true, true );
			var paste = BlueprintCallers.For( me )?.Job;
			check.True( paste is not null, "the paste is queued" );
			paste?.RunToEnd();
			var pasted = paste?.Roots.Where( x => x.IsValid() ).ToList() ?? new List<GameObject>();
			rig.Track( pasted );
			check.Equal( 200, pasted.Count, "the paste brought 200 roots: " + rig.LastReason );

			// 2. The stack: 50 chain-welded, frozen copies through the stack tool.
			var source = rig.Prop( new Vector3( -600f, 0f, 600f ), "bk_slice_stack" );
			check.True( stackTool.Act( me, source, new StackRequest { Count = 50, Weld = StackWeld.Chain, Freeze = true } ) is null, "the stack is queued" );
			var job = StackServerHost.State().For( me )?.Active;
			check.True( job is not null, "the stack runs" );
			for ( var i = 0; i < 30 && job is not null && !job.Done; i++ ) StackServerHost.Tick( RealTime.Now );
			var copies = job?.Copies().Where( x => x.IsValid() ).ToList() ?? new List<GameObject>();
			rig.Track( copies );
			check.Equal( 50, copies.Count, "the stack placed 50 copies" );

			// 3. The wires: three inputs off one output, one click group, so one hidden undo token.
			// (The wires go on through the wire tool itself: its click makes the token the undo takes.)
			var a = rig.Circuit( "gate.add", new Vector3( 0f, -600f, 600f ), "bk_slice_a" );
			var b = rig.Circuit( "gate.negate", new Vector3( 60f, -600f, 600f ), "bk_slice_b" );
			var c = rig.Circuit( "gate.negate", new Vector3( 120f, -600f, 600f ), "bk_slice_c" );
			var d = rig.Circuit( "gate.negate", new Vector3( 180f, -600f, 600f ), "bk_slice_d" );
			wireTool.Link( a, "Out", b, "A", 1 );
			wireTool.Link( a, "Out", c, "A", 1 );
			wireTool.Link( a, "Out", d, "A", 1 );
			var token = CircuitSystem.State().UndoTokens.TokenFor( me.Id, 1 );
			check.True( token.IsValid(), "the click group made one wire token" );
			check.Equal( 3, token.Records.Count, "the token holds exactly the three wires" );
			check.True( b.WireInto( "A" ) is not null && c.WireInto( "A" ) is not null && d.WireInto( "A" ) is not null, "all three wires are live" );

			// The three undos, newest first, in the same step: the wire token, the stack, the paste.
			var undos = listener.Undos;

			Player.RunUndo( me );
			check.Equal( undos + 1, listener.Undos, "the first undo ran" );
			check.Equal( "#circuit.undo.wire", listener.UndoName, "it is Circuit's wire token" );
			check.True( listener.Undone.Count == 1 && listener.Undone[0] == token.GameObject, "the entry held exactly the token" );
			check.True( token.GameObject.IsDestroyed, "the token is gone" );
			check.True( b.WireInto( "A" ) is null && c.WireInto( "A" ) is null && d.WireInto( "A" ) is null, "the token removed exactly its three wires" );
			check.True( a.IsValid() && b.IsValid() && c.IsValid() && d.IsValid(), "the wired gates stay" );

			Player.RunUndo( me );
			check.Equal( "#stack.undo", listener.UndoName, "the next undo is Stack's bundle" );
			check.Equal( 1, listener.Undone.Count, "the stack entry held one bundle" );
			var copiesWaiting = copies.Where( x => x.IsValid() && !x.IsDestroyed ).ToList();
			check.True( copiesWaiting.Count > 0, "the stack undo deferred some copies" );
			check.True( copiesWaiting.All( x => (x.Flags & GameObjectFlags.NotSaved) != 0 && !x.Enabled ), "the waiting copies were made inert at hand-over" );
			check.True( copiesWaiting.All( x => StackRemoval.IsPending( x ) ), "the surviving copies are pending in Stack's removal queue" );

			Player.RunUndo( me );
			check.Equal( "#blueprint.undo.paste", listener.UndoName, "the last undo is Blueprint's bundle" );
			check.Equal( 1, listener.Undone.Count, "the paste entry held one bundle" );
			var pastedWaiting = pasted.Where( x => x.IsValid() && !x.IsDestroyed ).ToList();
			check.True( pastedWaiting.Count > 0, "the paste undo deferred some roots" );
			check.True( pastedWaiting.All( x => (x.Flags & GameObjectFlags.NotSaved) != 0 && !x.Enabled ), "the waiting paste roots were made inert at hand-over" );
			check.True( pastedWaiting.All( x => BlueprintRemoval.IsPending( x ) ), "the surviving paste roots are pending in Blueprint's removal queue" );
			check.True( BuildkitRig.AllThere( copiesWaiting ), "the stack's pending copies stayed while the paste's undo ran" );

			// Tick until everything queued is destroyed. Blueprint: 200 roots; Stack: 50 copies with
			// their welds (at most three objects each) — each lane destroys at most RemoveObjectsPerTick
			// objects a step and stays within its budget plus one root.
			var policy = BlueprintPolicy.Current();
			var stackPolicy = StackServerHost.Policy();
			var blueprintSteps = 0;
			var stackSteps = 0;
			var over = 0;
			var guard = 60;
			while ( guard-- > 0 )
			{
				var blueprintBefore = BlueprintRemoval.Queue().ObjectsDestroyed;
				var stackBefore = StackRemoval.Queue().ObjectsDestroyed;

				CircuitSystem.Step( 0.02f );
				if ( !CircuitSystem.State().Removal.Within( 0.25 ) ) over++;

				var driver = BlueprintPasteDriver.For( Game.ActiveScene );
				driver.NewTick();
				driver.StepRemoval( false );
				if ( !driver.Removal.Within( 0.25 ) ) over++;
				if ( BlueprintRemoval.Queue().ObjectsDestroyed - blueprintBefore > policy.RemoveObjectsPerTick ) over++;

				var removal = StackServerHost.OpenRemoval( false );
				StackRemoval.Step( removal, stackPolicy.RemoveObjectsPerTick );
				if ( !removal.Within( 0.25 ) ) over++;
				if ( StackRemoval.Queue().ObjectsDestroyed - stackBefore > stackPolicy.RemoveObjectsPerTick ) over++;

				if ( BlueprintRemoval.Queue().PendingCount > 0 ) blueprintSteps++;
				if ( StackRemoval.Queue().PendingCount > 0 ) stackSteps++;
				if ( BlueprintRemoval.Queue().PendingCount == 0 && StackRemoval.Queue().PendingCount == 0 ) break;
			}

			// Everything is gone within the predicted steps: ceil(objects / RemoveObjectsPerTick) + 2.
			var blueprintBound = ( 200 + policy.RemoveObjectsPerTick - 1 ) / policy.RemoveObjectsPerTick + 2;
			var stackBound = ( 150 + stackPolicy.RemoveObjectsPerTick - 1 ) / stackPolicy.RemoveObjectsPerTick + 2;
			check.Equal( 0, BlueprintRemoval.Queue().PendingCount, "Blueprint's queue drained" );
			check.Equal( 0, StackRemoval.Queue().PendingCount, "Stack's queue drained" );
			check.True( blueprintSteps <= blueprintBound, $"the paste's 200 roots went within {blueprintBound} steps ({blueprintSteps})" );
			check.True( stackSteps <= stackBound, $"the stack's copies went within {stackBound} steps ({stackSteps})" );
			check.Equal( 0, over, "every removal step stayed within its budget plus one root and its object cap" );
			check.True( BuildkitRig.AllGone( pasted ), "the pasted roots are gone" );
			check.True( BuildkitRig.AllGone( copies ), "the stacked copies are gone" );
			check.Equal( 0, BlueprintRemoval.Queue().OwnerCount, "Blueprint's removal ring is empty" );
			check.Equal( 0, StackRemoval.Queue().OwnerCount, "Stack's removal ring is empty" );
			check.Equal( 0, CircuitRemoval.Queue().PendingCount, "Circuit's removal queue is empty" );
			check.Equal( 0, CircuitSystem.State().UndoTokens.Count, "no wire token stays listed" );
			check.Equal( undos + 3, listener.Undos, "three actions, three undos" );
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
