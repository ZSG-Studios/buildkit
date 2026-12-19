//
// Host only. A player's current blueprint on the host: what they copied or uploaded, ready to paste.
//

/// <summary>
/// The blueprint a player holds on the host.
/// </summary>
public sealed class BlueprintClip
{
	BlueprintShape shape;
	List<string> ids;

	/// <summary>
	/// The blueprint itself.
	/// </summary>
	public BlueprintData Data { get; private set; }

	/// <summary>
	/// The same blueprint as a Duplicator spawner, for Sandbox's limits and spawn events. It also installs
	/// the cloud packages the blueprint uses.
	/// </summary>
	public DuplicatorSpawner Spawner { get; private set; }

	/// <summary>
	/// True once the packages the blueprint uses are installed and it can be pasted.
	/// </summary>
	public bool IsReady => Data.Packages.Count == 0 || Spawner.IsReady;

	/// <summary>
	/// True when installing the packages the blueprint uses finished without success: it can never be pasted.
	/// </summary>
	public bool IsFailed => !IsReady && Spawner.Loading is { IsCompleted: true };

	/// <summary>
	/// Where every object sits, read from the JSON on the first paste and kept for the next.
	/// </summary>
	public BlueprintShape Shape => shape ??= BlueprintShape.Read( Data.Objects );

	/// <summary>
	/// Every object and component id in the blueprint, collected on the first paste and kept for the next.
	/// </summary>
	public List<string> Ids => ids ??= BlueprintSanitizer.CollectIds( Data.Objects );

	/// <summary>
	/// Holds <paramref name="data"/>, and starts installing its packages.
	/// </summary>
	public BlueprintClip( BlueprintData data )
	{
		Data = data;
		Spawner = new DuplicatorSpawner( data.ToDuplication(), data.Text );
	}
}
