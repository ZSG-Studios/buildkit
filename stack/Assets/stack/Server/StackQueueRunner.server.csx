/// <summary>
/// Drives the host's stack queue: one hidden, unsaved, unnetworked object in the scene whose fixed
/// update steps every queued stack. Created on demand by <see cref="Ensure"/>.
/// </summary>
public sealed class StackQueueRunner : Component
{
	/// <summary>
	/// The name of the runner's object.
	/// </summary>
	public const string ObjectName = "stack_queue";

	public readonly StackFixedPressure Pressure = new();
	public StackJobProfile Profile { get; set; }

	protected override void OnEnabled()
	{
		base.OnEnabled();
		Pressure.Attach( Scene );
	}

	protected override void OnDisabled()
	{
		Profile = null;
		Pressure.Detach();
		base.OnDisabled();
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;

		// Catch-up steps (a second step in one frame) skip the copy and removal lanes.
		var catchUp = StackTickMeter.BeginTick( Time.Delta * 1000 );
		var busy = Pressure.Busy();
		try
		{
			StackRunnerSlice sample = null;
			var profile = Profile;
			if ( profile is not null )
			{
				var afterPressure = StackClock.Now();
				var meter = StackTickMeter.State();
				if ( profile.Recorded >= 0 && profile.Recorded < profile.RunnerTicks.Count &&
					profile.Recorded < meter.Ring.Length && StackClock.State().Override is null &&
					Connection.Local != null && Connection.Local.IsHost && Connection.All.Count() == 1 )
					sample = profile.RunnerTicks[profile.Recorded];

				if ( sample is null || sample.Tick != 0 )
				{
					Profile = null;
					sample = null;
				}
				else
				{
					profile.Recorded++;
					sample.Tick = meter.Ticks + 1;
					sample.Start = meter.TickStart;
					sample.AfterPressure = afterPressure;
					sample.CatchUp = catchUp;
					sample.EntryBusy = busy;
					sample.BeforeHost = StackClock.Now();
				}
			}
			StackServerHost.Tick( Time.Now, busy || catchUp, Pressure, sample );
		}
		finally
		{
			StackTickMeter.EndTick();
		}
	}

	/// <summary>
	/// The scene's runner, created if there isn't one.
	/// </summary>
	public static StackQueueRunner Ensure( Scene scene )
	{
		if ( scene is null ) return null;

		var existing = scene.GetAll<StackQueueRunner>().FirstOrDefault();
		if ( existing.IsValid() ) return existing;

		// A new runner means a new scene (or none ran yet): drop removals queued in another one.
		StackRemoval.Forget( scene );

		var go = new GameObject( true, ObjectName );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		go.NetworkMode = NetworkMode.Never;
		return go.AddComponent<StackQueueRunner>();
	}

	/// <summary>
	/// Removes the scene's runner, if any.
	/// </summary>
	public static void Remove( Scene scene )
	{
		if ( scene is null ) return;

		foreach ( var runner in scene.GetAll<StackQueueRunner>().ToList() )
			runner.GameObject.Destroy();
	}
}
