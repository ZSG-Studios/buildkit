/// <summary>Limits a server owner saved outside this policy. Set <see cref="BlueprintPolicy.Saved"/> to have
/// them written over it whenever it is read.</summary>
public class BlueprintSavedLimits
{
	public virtual void Apply( BlueprintPolicy policy ) { }
}

/// <summary>
/// Blueprint's limits. The host reads them for every copy, transfer and paste, and the tool mirrors
/// the transfer limits to its owner so uploads are cut to the host's sizes. Permissive by default;
/// a host game (DarkRP Next) changes the values on <see cref="Current"/>.
/// </summary>
public sealed class BlueprintPolicy
{
	static readonly BlueprintPolicy current = new();

	/// <summary>Wall time from the paste request, including queue and load pauses. Never a minimum delay.</summary>
	public const double MaxPasteSeconds = 120.0;

	/// <summary>Removal target from handoff. Late work stays queued until safe to destroy.</summary>
	public const double MaxRemovalSeconds = 120.0;

	/// <summary>
	/// The policy every Blueprint action is checked against.
	/// </summary>
	public static BlueprintPolicy Current()
	{
		current.Saved?.Apply( current );
		return current;
	}

	/// <summary>The server owner's saved limits, null without any. <see cref="Reset"/> leaves it set.</summary>
	public BlueprintSavedLimits Saved { get; set; }

	/// <summary>
	/// The most root objects one blueprint may hold, for copies, uploads and pastes.
	/// </summary>
	public int MaxObjects { get; set; } = 500;

	/// <summary>
	/// The most objects in all, every root and every child under one, one blueprint may hold.
	/// </summary>
	public int MaxTotalObjects { get; set; } = 2000;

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
	/// The most root objects one paste brings in per tick, whatever their size.
	/// </summary>
	public int PastePerTick { get; set; } = 4;

	/// <summary>
	/// The most objects, children included, one paste brings onto the network per tick. A paste always
	/// brings in at least one root on its turn, so a root bigger than this still comes in, alone.
	/// </summary>
	public int PasteObjectsPerTick { get; set; } = 64;

	/// <summary>
	/// The most objects, children included, all pastes together bring onto the network per tick, shared
	/// round-robin between them; 0 for no server-wide cap.
	/// </summary>
	public int ServerPasteObjectsPerTick { get; set; } = 32;

	/// <summary>
	/// The most objects, children included, the host reads (deserializes) for pastes per tick, for all
	/// players together; 0 for no cap. A paste is read a group of roots at a time: roots that refer to
	/// each other (welds, links, wires) are one group and are read together, so their references
	/// resolve. A group bigger than this is read alone in its tick, and later reads wait for the next.
	/// </summary>
	public int PrepareObjectsPerTick { get; set; } = 8;

	/// <summary>
	/// Milliseconds of host time per fixed step for all pastes together: reading, bringing roots onto the
	/// network, switching constraints on and re-sending roots. Checked before each item (one read, one
	/// batch of roots, one re-send batch), so a step spends at most this plus one item. Catch-up steps
	/// (the engine running a second step in one frame) do no paste work. 0 or less lifts it.
	/// </summary>
	public double PasteMsPerTick { get; set; } = 1.5;

	/// <summary>
	/// The most objects, children included, one paste read (deserialize) batch takes. The paste's groups
	/// are read in reference order (a group another refers to first) and packed into batches of this
	/// size; one group that alone is bigger is read alone, and one bigger than
	/// <see cref="MaxGroupObjects"/> is refused.
	/// </summary>
	public int ReadSliceObjects { get; set; } = 8;

	/// <summary>
	/// The most objects, children included, a group of roots that refer to each other in a cycle (which
	/// no read order can split) may hold; a bigger one, also a single root holding more objects than
	/// this, is refused at copy and at paste ("too connected"). 0 or less lifts the cap.
	/// </summary>
	public int MaxGroupObjects { get; set; } = 24;

	/// <summary>
	/// Milliseconds of host time per fixed step for making copies: serializing selected roots a batch at
	/// a time, walking them for their groups, and the final checks and download start. The copy request
	/// itself only selects and answers. Catch-up steps make no copies. 0 or less lifts it.
	/// </summary>
	public double CopyMsPerTick { get; set; } = 1.0;

	/// <summary>
	/// The most roots one copy serializes per batch in the Copy lane.
	/// </summary>
	public int CopySliceRoots { get; set; } = 16;

	/// <summary>
	/// Milliseconds of host time per fixed step for removing big undone or cancelled pastes a few roots at
	/// a time, and for the undo-bundle sweep after it. Catch-up steps remove nothing. 0 or less lifts it.
	/// </summary>
	public double RemovalMsPerTick { get; set; } = 0.5;

	/// <summary>
	/// The most objects, children and link partners included, removed per fixed step; 0 or less for no
	/// cap. The first root of a step is always removed, even when it alone is bigger.
	/// </summary>
	public int RemoveObjectsPerTick { get; set; } = 64;

	/// <summary>
	/// The most objects, children included, one player's pastes may make the host read in a minute;
	/// 0 for no limit. It refills steadily and a full allowance holds one minute's worth, so a player
	/// may paste that much at once and then waits. A paste over what is left is refused ("cooldown").
	/// A blueprint bigger than the whole allowance still pastes once the allowance is full.
	/// </summary>
	public int ReadObjectsPerMinute { get; set; } = 4000;

	/// <summary>
	/// The most objects, children included, the host reads for pastes per second, for all players
	/// together; 0 for no limit. Reads wait, oldest first, while it is spent. It saves up to
	/// <see cref="MaxTotalObjects"/> (or one second's worth, if more), so the largest group a blueprint
	/// may hold can always be read.
	/// </summary>
	public int ServerReadObjectsPerSecond { get; set; } = 400;

	/// <summary>
	/// The most root objects the host copies (serializes) per second, for all players together; 0 for
	/// no limit. It saves up to <see cref="MaxObjects"/> (or one second's worth, if more), so the largest
	/// copy can always be made. A copy over what is left is refused ("server busy").
	/// </summary>
	public int CopyObjectsPerSecondTotal { get; set; } = 1000;

	/// <summary>
	/// How many roots a finished paste re-sends to clients per tick after switching its constraints on;
	/// 0 for all at once.
	/// </summary>
	public int ReleaseRootsPerTick { get; set; } = 8;

	/// <summary>
	/// How many characters per second one player's copy download or file upload moves, each way;
	/// 0 for no limit. The host paces downloads and refuses uploads that come in faster.
	/// </summary>
	public int TransferCharsPerSecond { get; set; } = 262_144;

	/// <summary>
	/// How many characters per second the host sends in copy downloads, to all players together, and
	/// how many all running uploads may bring in (it caps how many upload at once); 0 for no limit.
	/// </summary>
	public int ServerTransferCharsPerSecond { get; set; } = 4_194_304;

	/// <summary>
	/// The most blueprint characters the host keeps for all players together: every held blueprint and
	/// every upload coming in; 0 for no cap. A copy or upload that would pass it is refused.
	/// </summary>
	public int MaxHeldCharsTotal { get; set; } = 64_000_000;

	/// <summary>
	/// The most copies, of all players together, the host makes in any one second; 0 for no cap.
	/// </summary>
	public int CopiesPerSecondTotal { get; set; } = 8;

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
	/// The most pastes, of all players together, that may run at once; 0 for no limit. Later pastes
	/// wait in line, and the player is told theirs is queued. Each player runs one paste at a time either way.
	/// </summary>
	public int MaxRunningPastes { get; set; } = 8;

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
	/// How many uploads may come in at once, of all players together, so together they stay within
	/// <see cref="ServerTransferCharsPerSecond"/>; 0 for no cap (when either rate is off).
	/// </summary>
	public int MaxConcurrentUploads => TransferCharsPerSecond <= 0 || ServerTransferCharsPerSecond <= 0
		? 0 : Math.Max( 1, ServerTransferCharsPerSecond / TransferCharsPerSecond );

	/// <summary>
	/// Puts every limit back to its default.
	/// </summary>
	public void Reset()
	{
		MaxObjects = 500;
		MaxTotalObjects = 2000;
		MaxCopyDistance = 8192f;
		MaxChars = 8_000_000;
		ChunkChars = 16_000;
		PastePerTick = 4;
		PasteObjectsPerTick = 64;
		ServerPasteObjectsPerTick = 32;
		PrepareObjectsPerTick = 8;
		PasteMsPerTick = 1.5;
		ReadSliceObjects = 8;
		MaxGroupObjects = 24;
		CopyMsPerTick = 1.0;
		CopySliceRoots = 16;
		RemovalMsPerTick = 0.5;
		RemoveObjectsPerTick = 64;
		ReadObjectsPerMinute = 4000;
		ServerReadObjectsPerSecond = 400;
		CopyObjectsPerSecondTotal = 1000;
		ReleaseRootsPerTick = 8;
		TransferCharsPerSecond = 262_144;
		ServerTransferCharsPerSecond = 4_194_304;
		MaxHeldCharsTotal = 64_000_000;
		CopiesPerSecondTotal = 8;
		MaxAreaSize = 4096f;
		MaxPasteDistance = 8192f;
		MaxScale = 100f;
		PasteCooldown = 1f;
		CopyCooldown = 0.5f;
		UploadCooldown = 1f;
		MaxRunningPastes = 8;
		MaxPackages = 100;
		AllowOriginalPosition = true;
		Allow = null;
	}
}
