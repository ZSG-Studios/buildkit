/// <summary>Verify the optional Play consumer and standalone behavior without replacing the game policy.</summary>
public static class BuildkitSafeguardBridgeTests
{
	public static string Run()
	{
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null || Connection.All.Count() != 1 )
			return "Safeguard bridge tests require the disposable solo host.";
		var host = SafeguardHost.For( Game.ActiveScene );
		if ( !host.IsValid() ) return "Missing Safeguard host.";
		var check = new BuildkitCheck();
		var root = new GameObject( true, "buildkit_test_guard" );
		var other = new GameObject( true, "buildkit_test_untracked" );
		try
		{
			Expect( check, caller, other, false, true, "untracked stays neutral" );
			Restored( check, caller );
			DeferredStack( check, host, caller );
			if ( !host.TrackSpawn( root, caller ) ) return "Could not track the disposable root.";
			Expect( check, caller, root, true, true, "owner can duplicate" );
			Expect( check, null, root, false, false, "missing tracked caller" );
			if ( !host.MarkPaid( root ) ) return "Could not mark the disposable root paid.";
			Expect( check, caller, root, false, true, "owner edit remains valid" );
			Expect( check, caller, root, true, false, "paid duplicate refused" );
			Standalone( check, caller, root );
			Expect( check, caller, root, true, false, "consumer restored" );
			root.Parent = other;
			Expect( check, caller, root, false, false, "detached ledger identity cannot become untracked" );
			return check.Result();
		}
		finally
		{
			if ( root.IsValid() ) root.DestroyImmediate();
			if ( other.IsValid() ) other.DestroyImmediate();
		}
	}

	// A loaded object has an Ownable and no spawn event.
	static void Restored( BuildkitCheck check, Connection caller )
	{
		var loaded = new GameObject( true, "buildkit_test_guard_loaded" );
		try
		{
			Ownable.Set( loaded, caller );
			Expect( check, null, loaded, false, false, "restored build refuses anyone but its owner" );
			Expect( check, caller, loaded, false, true, "restored owner can edit" );
			Expect( check, caller, loaded, true, true, "restored owner can duplicate" );
		}
		finally { if ( loaded.IsValid() ) loaded.DestroyImmediate(); }
	}

	static void DeferredStack( BuildkitCheck check, SafeguardHost host, Connection caller )
	{
		var source = new GameObject( false, "buildkit_test_guard_stack" );
		StackJob job = null;
		try
		{
			source.Tags.Add( "removable" );
			source.WorldPosition = Vector3.Up * 8000f;
			source.AddComponent<Prop>().Model = Model.Cube;
			var box = source.AddComponent<BoxCollider>();
			box.Scale = Model.Cube.Bounds.Size;
			box.Center = Model.Cube.Bounds.Center;
			source.AddComponent<Rigidbody>().MotionEnabled = false;
			source.Enabled = true;
			check.True( host.TrackSpawn( source, caller ), "Stack source registered" );
			var request = new StackRequest { Count = 3, Freeze = true };
			job = new StackJob( caller, source, request, StackServerHost.Placements( source, request ), null );
			check.True( !job.Step( 1 ) && job.Copies().Count == 1 && job.Remaining() == 2, "two copies pending after first slice" );
			if ( job.Copies().Count != 1 ) return;
			var first = job.Copies()[0];
			check.True( first.IsValid() && first != source, "first copy exists" );
			check.True( host.MarkPaid( source ) && !StackBuildGuard.Allows( caller, source, true ) &&
				OwnableExtensions.HasAccess( source, caller ), "paid veto despite retained stock rights" );
			check.True( job.Step( 2 ) && job.Done, "installed veto ends deferred job" );
			check.True( job.Copies().Count == 1 && job.Copies()[0] == first && first.IsValid() &&
				!first.IsDestroyed, "only the original first copy survives" );
		}
		finally
		{
			if ( job is not null )
			{
				job.Stop();
				foreach ( var copy in job.Copies() )
					if ( copy.IsValid() && copy != source ) copy.DestroyImmediate();
			}
			if ( source.IsValid() ) source.DestroyImmediate();
		}
	}

	static void Expect( BuildkitCheck check, Connection caller, GameObject target, bool duplicate, bool expected, string label )
	{
		check.True( CircuitBuildGuard.Allows( caller, target, duplicate ) == expected, "Circuit " + label );
		check.True( BlueprintBuildGuard.Allows( caller, target, duplicate ) == expected, "Blueprint " + label );
		check.True( StackBuildGuard.Allows( caller, target, duplicate ) == expected, "Stack " + label );
		check.True( AlignBuildGuard.Allows( caller, target, duplicate ) == expected, "Align " + label );
		check.True( SignBuildGuard.Allows( caller, target, duplicate ) == expected, "Sign " + label );
		check.True( SurfaceBuildGuard.Allows( caller, target, duplicate ) == expected, "Surface " + label );
	}

	// All the guards use the same template. Exercise its failure paths on one isolated instance.
	static void Standalone( BuildkitCheck check, Connection caller, GameObject root )
	{
		var saved = CircuitBuildGuard.Current();
		var rule = CircuitBuildGuard.Rule();
		CircuitBuildGuard.Use( null );
		try
		{
			CircuitBuildGuard.Install( null );
			check.True( CircuitBuildGuard.Allows( caller, root, true ), "standalone has no extra veto" );
			check.True( !BlueprintBuildGuard.Allows( caller, root, true ), "separate addon retains its veto" );
			CircuitBuildGuard.Install( ( actor, target, copy ) => { throw new InvalidOperationException( "fixture veto" ); } );
			check.True( !CircuitBuildGuard.Allows( caller, root, true ), "exception denies" );
			CircuitBuildGuard.Install( ( actor, target, copy ) =>
			{
				CircuitBuildGuard.Install( null );
				return true;
			} );
			check.True( !CircuitBuildGuard.Allows( caller, root, true ), "replacement invalidates pending approval" );
			CircuitBuildGuard.Install( ( actor, target, copy ) =>
			{
				CircuitBuildGuard.Allows( actor, target, copy );
				return true;
			} );
			check.True( !CircuitBuildGuard.Allows( caller, root, true ), "ignored recursive refusal still denies" );
		}
		finally
		{
			CircuitBuildGuard.Install( saved );
			CircuitBuildGuard.Use( rule );
		}
	}
}
