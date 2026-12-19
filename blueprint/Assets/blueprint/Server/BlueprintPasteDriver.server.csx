//
// Host only. Steps queued pastes once per tick. Lives on its own host-only object that is never
// networked, and removes itself when its paste is done.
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
		return runner;
	}

	/// <summary>
	/// Removes every runner in <paramref name="scene"/> without finishing their pastes.
	/// </summary>
	public static void StopAll( Scene scene )
	{
		if ( !scene.IsValid() ) return;

		foreach ( var runner in scene.GetAllComponents<BlueprintPasteDriver>().ToList() )
			runner.GameObject.Destroy();
	}

	protected override void OnUpdate()
	{
		if ( job is null || job.IsDone )
		{
			GameObject.Destroy();
			return;
		}

		if ( !job.Step( BlueprintPolicy.Current().PastePerTick ) ) return;

		if ( !job.IsCancelled )
		{
			Notices.SendLocalizedNotice( owner, "check_circle", BlueprintLook.Accent, "#blueprint.pasted",
				new() { { "count", job.Total.ToString() } }, 3 );
		}

		GameObject.Destroy();
	}
}
