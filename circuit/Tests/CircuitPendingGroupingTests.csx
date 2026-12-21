/// <summary>Queued roots must not gain grouping links when their welds go inactive.</summary>
public static class CircuitPendingGroupingTests
{
	static GameObject End( GameObject root )
	{
		foreach ( var child in root.Children )
			if ( child.IsValid() && !child.IsDestroyed && child.Tags.Has( CircuitGrouping.Tag ) ) return child;
		return null;
	}

	static bool Matches( GameObject root, GameObject expected, GameObject peer )
	{
		int count = 0;
		foreach ( var child in root.Children )
		{
			if ( !child.IsValid() || child.IsDestroyed || !child.Tags.Has( CircuitGrouping.Tag ) ) continue;
			if ( child != expected || child.Parent != root || child.Name != CircuitGrouping.ObjectName ) return false;
			var link = child.Components.Get<ManualLink>( FindMode.EverythingInSelf );
			if ( !link.IsValid() || !CircuitGrouping.IsStamped( link ) || !peer.IsValid() ||
				link.Body != peer || link.SignalTarget != peer.GetComponent<ManualLink>( true ) ) return false;
			count++;
		}
		return count == (expected is null ? 0 : 1);
	}

	static void Case( CircuitCheck check, bool welded, bool removeSource, bool live )
	{
		var rig = new CircuitTestRig();
		var queue = CircuitRemoval.Queue();
		var name = live ? "live weld loss" : (removeSource ? "queued source" : "queued target") +
			(welded ? " weld" : " existing pair");
		try
		{
			var at = new Vector3( -3500, 900 + (welded ? 256 : 0) + (removeSource ? 128 : 0) + (live ? 512 : 0), 4200 );
			var source = (CircuitConstant)rig.Spawn( "input.constant", at );
			var target = (CircuitForcer)rig.Spawn( "physics.forcer", at + Vector3.Forward * 32 );
			target.Length = 1;
			var a = source.GameObject;
			var b = target.GameObject;
			var leaving = removeSource ? a : b;
			var staying = removeSource ? b : a;
			var survivorId = staying.Id;
			Ownable.Set( a, Connection.Local );
			Ownable.Set( b, Connection.Local );
			FixedJoint joint = null;
			if ( welded )
			{
				staying.AddComponent<BoxCollider>().Scale = new Vector3( 8, 8, 8 );
				staying.AddComponent<Rigidbody>().MotionEnabled = false;
				joint = leaving.AddComponent<FixedJoint>();
				joint.Body = staying;
				joint.EnableCollision = false;
				check.True( joint.Active, name + " active before admission" );
			}
			source.Value = 16;
			CircuitSystem.Step( 0.02f );
			var result = CircuitLimits.Link( new CircuitLinkRequest {
				Caller = Connection.Local, Source = source, Output = "Out", Target = target, Input = "Force"
			} );
			check.Equal( null, result.Reason, name + " admission" );
			if ( result.Reason is not null ) return;
			rig.Run( 3, 0.02f );
			var wire = target.WireInto( "Force" );
			var left = End( a );
			var right = End( b );
			check.True( a.Root == a && b.Root == b && a != b && !CircuitLimits.IsPendingRoot( a ) &&
				!CircuitLimits.IsPendingRoot( b ) && wire is not null && wire.Source == source && target.Force == 16,
				name + " live connected roots" );
			check.True( (left is null) == welded && (right is null) == welded &&
				Matches( a, left, right ) && Matches( b, right, left ), name + " initial grouping" );

			if ( live )
			{
				joint.Enabled = false;
				check.True( !joint.Active && !CircuitGrouping.JointGrouped( a, b ), "live weld no longer groups the roots" );
				rig.Run( 6, 0.02f );
				left = End( a );
				right = End( b );
				check.True( source.Active && target.Active && target.WireInto( "Force" ) == wire &&
					left.IsValid() && right.IsValid() && Matches( a, left, right ) && Matches( b, right, left ),
					"losing a live weld restores exactly one reciprocal pair" );
				return;
			}

			var destroyed = queue.Destroyed;
			check.Equal( 1, CircuitRemoval.Take( new[] { leaving }, Connection.Local.Id, null, 0 ), name + " queued" );
			// Catch-up ticks sweep the live roots but cannot drain the removal queue.
			// No assumption about when the retiring connection stops carrying a signal.
			for ( int i = 0; i < 6; i++ )
			{
				CircuitSystem.Step( 0.02f, true );
				check.True( queue.PendingCount == 1 && CircuitRemoval.IsPending( leaving ) &&
					!leaving.Enabled && !leaving.IsDestroyed && !CircuitLimits.IsPendingRoot( staying ) &&
					staying.Enabled && staying.Id == survivorId && (!welded || !joint.Active),
					$"{name} pending step {i}" );
				check.True( Matches( a, left, right ) && Matches( b, right, left ),
					$"{name} grouping changed on catch-up step {i}" );
			}
			// A disabled target no longer gets a wire sweep. Exercise both public argument orders too.
			CircuitGrouping.Ensure( staying, leaving );
			CircuitGrouping.Ensure( leaving, staying );
			check.True( Matches( a, left, right ) && Matches( b, right, left ), name + " pending ensure" );
			rig.Run( 4, 0.02f );
			check.True( queue.PendingCount == 0 && queue.Destroyed == destroyed + 1 &&
				(!leaving.IsValid() || leaving.IsDestroyed) && staying.IsValid() && !staying.IsDestroyed &&
				staying.Id == survivorId && staying.Root == staying, name + " only queued root retired" );
			if ( removeSource )
				check.True( target.Active && target.WireInto( "Force" ) is null && target.Force == 0 &&
					!target.Output( "Hit" ).IsOn && target.LastTarget is null && target.LastForce == Vector3.Zero,
					name + " dead input pruned after destruction" );
			else
				check.True( source.Active && CircuitTestRig.Number( source ) == 16, name + " surviving source intact" );
		}
		finally
		{
			if ( queue.PendingCount > 0 ) CircuitSystem.Step( 0.02f );
			rig.Dispose();
		}
	}

	public static string Run()
	{
		if ( CircuitRemoval.Queue().PendingCount != 0 ) return "requires empty removal queue";
		var check = new CircuitCheck();
		Case( check, true, true, true );
		foreach ( var removeSource in new[] { true, false } )
			foreach ( var welded in new[] { false, true } )
			{
				if ( CircuitRemoval.Queue().PendingCount != 0 ) return "previous removal did not drain";
				Case( check, welded, removeSource, false );
			}
		return check.Result();
	}
}
