/// <summary>
/// A paste that throws stops at once: nothing of it stays, its place is free, the player is told and
/// the next paste of the same blueprint works.
/// </summary>
public static class BuildkitPasteFailureTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( 7 );
		var made = new List<GameObject>();
		try
		{
			var constant = (CircuitConstant)rig.Circuit( "input.constant", new Vector3( 0f, 0f, 0f ), "bk_fail_const" );
			constant.Value = 1;
			var lamp = rig.Circuit( "display.lamp", new Vector3( 60f, 0f, 0f ), "bk_fail_lamp" );
			check.Equal( null, rig.Wire( constant, "Out", lamp, "On" ), "the constant wires into the lamp" );
			var text = rig.Copy( constant.GameObject );
			var data = text is null ? null : BlueprintData.Read( text );
			check.True( data is not null && data.Count == 2, "two wired parts copy: " + rig.LastReason );
			if ( data is null ) return check.Result();

			// One root a slice, so there is a halfway.
			var policy = BlueprintPolicy.Current();
			policy.ReadSliceObjects = 1;
			policy.PasteMsPerTick = 0;
			policy.RemovalMsPerTick = 0;
			policy.PrepareObjectsPerTick = 0;
			policy.ReadObjectsPerMinute = 0;
			policy.ServerReadObjectsPerSecond = 0;

			foreach ( var halfway in new[] { true, false } )
			{
				var name = halfway ? "halfway: " : "after the read: ";
				var seen = new List<GameObject>();
				var job = Job( rig, data );
				if ( halfway )
				{
					job.SliceRead = x =>
					{
						seen.AddRange( x.Roots );
						throw new Exception( "buildkit test, halfway" );
					};
				}
				else
				{
					job.OnPrepared = x =>
					{
						seen.AddRange( x.Roots );
						throw new Exception( "buildkit test, after the read" );
					};
				}

				var driver = Run( job );
				check.True( job.IsDone && job.IsCancelled && job.Refusal == BlueprintPasteJob.FailedReason, name + "the paste stops: " + job.Refusal );
				check.True( seen.Count == (halfway ? 1 : 2) && seen.All( x => Gone( x ) ), name + $"all it made is removed ({seen.Count})" );
				check.True( job.Roots.Count == 0 && driver.RunningCount == 0 && driver.QueuedCount == 0, name + "its place and size are free" );
				made.AddRange( seen );
			}

			CircuitSystem.Step( 0 );
			var next = Job( rig, data );
			Run( next );
			made.AddRange( next.Roots );
			check.True( next.IsDone && !next.IsCancelled && next.Roots.Count == 2, "the next paste works: " + next.Refusal );
			CircuitSystem.Step( 0 );
			var parts = next.Roots.Select( x => x.Components.Get<CircuitComponent>( FindMode.EverythingInSelf ) ).Where( x => x.IsValid() ).ToList();
			var pasted = parts.FirstOrDefault( x => x.WireInto( "On" ) is not null );
			check.True( pasted is not null && parts.Contains( pasted.WireInto( "On" ).Source as CircuitComponent ),
				"its wire reads the pasted constant" );
			check.True( lamp.WireInto( "On" ) is { } wire && wire.Source == constant, "the original wire is unchanged" );
		}
		finally
		{
			rig.Track( made.Where( x => x.IsValid() && !x.IsDestroyed ).ToArray() );
			rig.Clean();
		}
		return check.Result();
	}

	static BlueprintPasteJob Job( BuildkitRig rig, BlueprintData data ) =>
		new( Game.ActiveScene, rig.Caller, data, new Transform( rig.Base + Vector3.Up * 400f ), true, true );

	static BlueprintPasteDriver Run( BlueprintPasteJob job )
	{
		var driver = BlueprintPasteDriver.For( Game.ActiveScene );
		driver.Enqueue( job );
		for ( var i = 0; i < 20 && !job.IsDone; i++ )
		{
			driver.NewTick();
			driver.StepPastes();
		}
		return driver;
	}

	static bool Gone( GameObject go ) => !go.IsValid() || go.IsDestroyed || BlueprintRemoval.IsPending( go );
}
