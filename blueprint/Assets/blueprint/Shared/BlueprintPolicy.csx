/// <summary>
/// Blueprint's limits. The host reads them for every copy, transfer and paste, and the tool mirrors
/// the transfer limits to its owner so uploads are cut to the host's sizes. Permissive by default;
/// a host game (DarkRP Next) changes the values on <see cref="Current"/>.
/// </summary>
public sealed class BlueprintPolicy
{
	static readonly BlueprintPolicy current = new();

	/// <summary>
	/// The policy every Blueprint action is checked against.
	/// </summary>
	public static BlueprintPolicy Current() => current;

	/// <summary>
	/// The most root objects one blueprint may hold, for copies, uploads and pastes.
	/// </summary>
	public int MaxObjects { get; set; } = 500;

	/// <summary>
	/// The most objects in all, every root and every child under one, one blueprint may hold.
	/// </summary>
	public int MaxTotalObjects { get; set; } = 5000;

	/// <summary>
	/// How far from the copying player an area selection may be centred, in world units.
	/// </summary>
	public float MaxCopyDistance { get; set; } = 8192f;

	/// <summary>
	/// The largest blueprint, in characters of JSON, that may be copied, uploaded or downloaded.
	/// </summary>
	public int MaxChars { get; set; } = 8_000_000;

	/// <summary>
	/// The size of one transfer chunk, in characters.
	/// </summary>
	public int ChunkChars { get; set; } = 16_000;

	/// <summary>
	/// How many root objects a queued paste brings in per tick.
	/// </summary>
	public int PastePerTick { get; set; } = 4;

	/// <summary>
	/// The largest edge of an area selection box, in world units.
	/// </summary>
	public float MaxAreaSize { get; set; } = 4096f;

	/// <summary>
	/// How far from the pasting player a paste may be placed, in world units. Checked against the aim
	/// point and against every object the paste would make, also for a paste at the original position.
	/// </summary>
	public float MaxPasteDistance { get; set; } = 8192f;

	/// <summary>
	/// The largest world scale, along any axis, a pasted object may have. Reach only measures where
	/// objects sit, so this keeps one huge object from covering the map.
	/// </summary>
	public float MaxScale { get; set; } = 100f;

	/// <summary>
	/// Seconds a player waits between two pastes.
	/// </summary>
	public float PasteCooldown { get; set; } = 1f;

	/// <summary>
	/// Seconds a player waits between two copies. A copy is a small request that makes the host
	/// serialize a whole contraption and send it back.
	/// </summary>
	public float CopyCooldown { get; set; } = 0.5f;

	/// <summary>
	/// Seconds a player waits between starting two uploads. Each accepted upload makes the host read
	/// the whole blueprint and start installing the cloud packages it names.
	/// </summary>
	public float UploadCooldown { get; set; } = 1f;

	/// <summary>
	/// The most pastes, of all players together, that may run at once; 0 for no limit. Each player
	/// runs at most one paste at a time either way.
	/// </summary>
	public int MaxRunningPastes { get; set; }

	/// <summary>
	/// The most cloud packages one blueprint may name. The host installs each one an uploaded
	/// blueprint names before it can be pasted.
	/// </summary>
	public int MaxPackages { get; set; } = 100;

	/// <summary>
	/// Whether players may paste a blueprint back where it was copied.
	/// </summary>
	public bool AllowOriginalPosition { get; set; } = true;

	/// <summary>
	/// An extra rule for who may use Blueprint at all: null to allow everyone, or a function that
	/// returns null to allow a player or a refusal reason code to refuse them.
	/// </summary>
	public System.Func<Connection, string> Allow { get; set; }

	/// <summary>
	/// The most chunks one transfer may take at these sizes.
	/// </summary>
	public int MaxChunks => ChunkChars <= 0 ? 0 : (MaxChars + ChunkChars - 1) / ChunkChars;

	/// <summary>
	/// Puts every limit back to its default.
	/// </summary>
	public void Reset()
	{
		MaxObjects = 500;
		MaxTotalObjects = 5000;
		MaxCopyDistance = 8192f;
		MaxChars = 8_000_000;
		ChunkChars = 16_000;
		PastePerTick = 4;
		MaxAreaSize = 4096f;
		MaxPasteDistance = 8192f;
		MaxScale = 100f;
		PasteCooldown = 1f;
		CopyCooldown = 0.5f;
		UploadCooldown = 1f;
		MaxRunningPastes = 0;
		MaxPackages = 100;
		AllowOriginalPosition = true;
		Allow = null;
	}
}
