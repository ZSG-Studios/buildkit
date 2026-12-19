/// <summary>
/// The owner's side of a Blueprint tool: the blueprint they hold (to save, show and paste), the
/// download coming in from the host, and the ghost that previews it. One per tool, found with
/// <see cref="For"/>, so the shared tool only names this type inside its methods.
/// </summary>
public sealed class BlueprintClipboard
{
	static readonly Dictionary<BlueprintTool, BlueprintClipboard> clipboards = new();

	/// <summary>
	/// <paramref name="tool"/>'s clipboard, made on first use.
	/// </summary>
	public static BlueprintClipboard For( BlueprintTool tool )
	{
		if ( clipboards.TryGetValue( tool, out var clipboard ) ) return clipboard;

		foreach ( var gone in clipboards.Keys.Where( x => !x.IsValid() ).ToList() )
			clipboards.Remove( gone );

		clipboard = new BlueprintClipboard();
		clipboards[tool] = clipboard;
		return clipboard;
	}

	/// <summary>
	/// The blueprint held, or null.
	/// </summary>
	public BlueprintData Data { get; private set; }

	/// <summary>
	/// The download in progress, if any.
	/// </summary>
	public BlueprintAssembler Download { get; private set; } = new();

	/// <summary>
	/// The paste preview of <see cref="Data"/>.
	/// </summary>
	public BlueprintGhost Ghost { get; private set; } = new();

	/// <summary>
	/// Holds <paramref name="data"/> (null to hold nothing) and previews it.
	/// </summary>
	public void Hold( BlueprintData data )
	{
		Data = data;
		Ghost.Load( data );
	}

	/// <summary>
	/// A blueprint uploading to the host, held only once the host accepts it (see <see cref="Settle"/>).
	/// </summary>
	public BlueprintData Pending { get; set; }

	/// <summary>
	/// Ends the pending upload: holds it when the host <paramref name="accepted"/> it, otherwise keeps
	/// whatever was held before, which is what the host still has too.
	/// </summary>
	public void Settle( bool accepted )
	{
		if ( accepted && Pending is not null ) Hold( Pending );
		Pending = null;
	}

	/// <summary>
	/// Takes chunk <paramref name="index"/> of <paramref name="count"/> of a download of
	/// <paramref name="length"/> characters, and holds the blueprint once it's whole. Every chunk but the
	/// last is full, so the first one says the host's chunk size. Returns null, or a refusal reason code.
	/// </summary>
	public string Receive( int index, int count, int length, string chunk, int maxChars )
	{
		if ( index == 0 )
		{
			var reason = Download.Begin( length, count, maxChars, chunk?.Length ?? 0 );
			if ( reason is not null ) return reason;
		}

		if ( !Download.IsActive ) return null;

		var refused = Download.Add( index, chunk );
		if ( refused is not null || !Download.IsComplete ) return refused;

		var data = BlueprintData.Read( Download.Text() );
		Download.Reset();
		if ( data is null ) return "blueprint.refuse.bad_file";

		Hold( data );
		return null;
	}
}
