/// <summary>
/// Each addon's policy still holds with all four loaded, and tightening one addon's limits leaves the
/// others alone: Stack's per-stack limit, Blueprint's object limit, Circuit's wire and component limits
/// and Align's move distance each refuse with their own code, while the other addons go on working.
/// Circuit components that come in through a Blueprint paste count toward their owner's Circuit cap.
/// </summary>
public static class BuildkitPolicyTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( 2 );
		var me = Connection.Local;
		try
		{
			var a = rig.Circuit( "gate.add", Vector3.Zero, "bk_policy_a" );
			var b = rig.Circuit( "gate.add", new Vector3( 60f, 0f, 0f ), "bk_policy_b" );
			var prop = rig.Prop( new Vector3( 0f, 120f, 0f ), "bk_policy_prop" );

			// Tighten every addon at once.
			var wires = CircuitPolicy.Current().MaxWiresPerComponent;
			var move = AlignServerHost.Policy().MaxMoveDistance;
			StackServerHost.Policy().MaxPerStack = 2;
			BlueprintPolicy.Current().MaxObjects = 1;
			CircuitPolicy.Current().MaxWiresPerComponent = 1;
			AlignServerHost.Policy().MaxMoveDistance = 50f;

			// Stack: over its per-stack limit, refused with its own code; within it, allowed.
			check.Equal( "stack.refuse.limit", StackServerHost.Check( me, prop, new StackRequest { Count = 3 }, RealTime.Now )?.Reason, "Stack's per-stack limit holds" );
			check.Equal( null, StackServerHost.Check( me, prop, new StackRequest { Count = 2 }, RealTime.Now )?.Reason, "a stack within it is allowed" );

			// Circuit: one wire per component; a second input on the same gate is refused.
			check.Equal( null, rig.Wire( a, "Out", b, "A" ), "one wire is allowed" );
			check.Equal( "circuit.refuse.too_many_wires", rig.Wire( a, "Out", b, "B" ), "Circuit's wire limit holds" );

			// Blueprint: the two wired gates are two roots, over its one-object limit.
			check.True( rig.Copy( a.GameObject ) is null, "the wired pair isn't copied" );
			check.Equal( "blueprint.refuse.too_many", rig.LastReason, "Blueprint's object limit holds" );
			check.True( rig.Copy( prop ) is not null, "a single prop still copies: " + rig.LastReason );

			// Align: a move further than its limit is refused; a short one goes through.
			var set = new AlignConstructSet();
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, prop, prop.WorldPosition, Vector3.Zero ) );
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, null, prop.WorldPosition + Vector3.Up * 200f, Vector3.Zero ) );
			var far = AlignHost.Hooks().Act( me, new AlignActionRequest { Mode = AlignActionMode.MoveToPoint, Target = prop, Constructs = set } );
			check.Equal( "align.refuse.too_far", far.Reason, "Align's move distance holds" );
			set.Clear();
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, prop, prop.WorldPosition, Vector3.Zero ) );
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, null, prop.WorldPosition + Vector3.Up * 20f, Vector3.Zero ) );
			var near = AlignHost.Hooks().Act( me, new AlignActionRequest { Mode = AlignActionMode.MoveToPoint, Target = prop, Constructs = set } );
			check.Equal( null, near.Reason, "a short move is allowed" );
			if ( near.UndoMarker.IsValid() ) near.UndoMarker.DestroyImmediate();

			// Back to the defaults: nothing an addon tightened leaked into another.
			StackServerHost.Policy().Reset();
			BlueprintPolicy.Current().Reset();
			BlueprintPolicy.Current().CopyCooldown = 0f;
			BlueprintPolicy.Current().PasteCooldown = 0f;
			CircuitPolicy.Current().MaxWiresPerComponent = wires;
			AlignServerHost.Policy().MaxMoveDistance = move;
			check.Equal( null, rig.Wire( a, "Out", b, "B" ), "with the limit back, the second wire is allowed" );

			// Pasted Circuit components belong to the paster and count toward Circuit's cap.
			var before = CircuitLimits.Owned( me );
			check.True( rig.Copy( a.GameObject ) is not null, "the wired pair copies once Blueprint's limit is back: " + rig.LastReason );
			var roots = rig.Paste( new Vector3( 0f, 0f, 400f ) );
			check.Equal( 2, roots.Count, "the pair pastes: " + rig.LastReason );
			check.Equal( before + 2, CircuitLimits.Owned( me ), "the pasted components count toward the owner's Circuit cap" );
			CircuitPolicy.Current().MaxComponentsPerPlayer = CircuitLimits.Owned( me );
			check.Equal( "circuit.refuse.component_limit", CircuitLimits.CheckSpawn( me ), "so the cap is reached and the next spawn is refused" );
		}
		finally
		{
			rig.Clean();
		}

		return check.Result();
	}
}
