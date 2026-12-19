//
// Host only. Steps queued pastes once per tick. Lives on its own host-only object that is never
// networked, and removes itself when its paste is done. A paste whose player left is cancelled
// between steps, as Sandbox's Duplicator stops a paste whose spawn context went away.
//

using Sandbox.UI;

/// <summary>
/// Runs one <see cref="BlueprintPasteJob"/> a few roots per tick.
/// </summary>
public sealed class BlueprintPasteDriver : Component
{
	BlueprintPasteJob job;
	Connection owner;

	/// <summary>
	/// The id of the connection the paste belongs to. The paste is cancelled once no connection has it.
	/// </summary>
	public Guid OwnerId { get; set; }

	/// <summary>
	/// Starts running <paramref name="paste"/> in <paramref name="scene"/>, telling <paramref name="pastedBy"/>
	/// when it is done.
	/// </summary>
	public static BlueprintPasteDriver Start( Scene scene, BlueprintPasteJob paste, Connection pastedBy )
	{
		var go = scene.CreateObject( true );
		go.Name = "blueprint paste";
		go.NetworkMode = NetworkMode.Never;

		var runner = go.AddComponent<BlueprintPasteDriver>();
		runner.job = paste;
		runner.owner = pastedBy;
		runner.OwnerId = pastedBy?.Id ?? Guid.Empty;
		return runner;
	}

	/// <summary>
	/// Removes every runner in <paramref name="scene"/> without finishing their pastes.
	/// </summary>
	public static void StopAll( Scene scene )
	{
		if ( !scene.IsValid() ) return;

		foreach ( var runner in scene.GetAllComponents<BlueprintPasteDriver>().ToList() )
		{
			// Destroy waits for the end of the frame; with no job the runner is no longer Running now.
			runner.job = null;
			runner.GameObject.Destroy();
		}
	}

	/// <summary>
	/// How many pastes in <paramref name="scene"/>, of every player, are still coming in. A paste whose
	/// player left doesn't count: it is cancelled on its next tick.
	/// </summary>
	public static int Running( Scene scene )
	{
		if ( !scene.IsValid() ) return 0;

		return scene.GetAllComponents<BlueprintPasteDriver>().Count( x => x.IsRunning );
	}

	/// <summary>
	/// True while this runner's paste is still coming in and its player is still here.
	/// </summary>
	public bool IsRunning => job is { IsDone: false } && Connection.Find( OwnerId ) is not null;

	protected override void OnUpdate() => Tick();

	/// <summary>
	/// One tick: cancels the paste if its player left, otherwise brings in the next few roots.
	/// Removes the runner and returns true once the paste is done.
	/// </summary>
	public bool Tick()
	{
		if ( job is null || job.IsDone )
		{
			GameObject.Destroy();
			return true;
		}

		if ( Connection.Find( OwnerId ) is null )
		{
			job.Cancel();
			GameObject.Destroy();
			return true;
		}

		if ( !job.Step( BlueprintPolicy.Current().PastePerTick ) ) return false;

		if ( !job.IsCancelled )
		{
			Notices.SendLocalizedNotice( owner, "check_circle", BlueprintLook.Accent, "#blueprint.pasted",
				new Dictionary<string, string> { { "count", job.Total.ToString() } }, 3 );
		}

		GameObject.Destroy();
		return true;
	}
}
