//
// Host only. A player's current blueprint on the host: what they copied or uploaded, ready to paste.
//

/// <summary>
/// The blueprint a player holds on the host.
/// </summary>
public sealed class BlueprintClip
{
	BlueprintShape shape;
	BlueprintClusters clusters;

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
	/// The package decision is separate from starting a download.
	/// </summary>
	public static string PackageRefusal( bool ready, bool completed )
	{
		if ( ready ) return null;
		return completed ? "blueprint.refuse.packages" : "blueprint.refuse.loading";
	}

	/// <summary>
	/// Where every object sits, cached during copy or read on first paste for uploads.
	/// </summary>
	public BlueprintShape Shape => shape ??= BlueprintShape.Read( Data.Objects );

	/// <summary>
	/// Whether the clip already holds its transforms, without triggering a lazy read.
	/// </summary>
	public bool HasShape => shape is not null;

	/// <summary>
	/// The groups of roots a paste reads together, and every id the blueprint holds: walked by the first
	/// paste, a few roots per tick (<see cref="BlueprintClusters.Step"/>), and kept for the next.
	/// </summary>
	public BlueprintClusters Clusters
	{
		get
		{
			if ( clusters is null || ((clusters.IsComplete || clusters.Walked > 0) && !clusters.Matches( Data.Objects )) )
				clusters = new BlueprintClusters();
			return clusters;
		}
	}

	/// <summary>
	/// Holds <paramref name="data"/>, and starts installing its packages.
	/// </summary>
	public BlueprintClip( BlueprintData data, BlueprintShape copiedShape = null )
	{
		Data = data;
		Spawner = new DuplicatorSpawner( data.ToDuplication(), data.Text );
		if ( copiedShape is not null && copiedShape.Roots == data.Count && copiedShape.Count == data.TotalObjects )
			shape = copiedShape;
	}
}
