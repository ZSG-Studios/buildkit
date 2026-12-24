using System.Text.Json.Nodes;

/// <summary>
/// Everything Surface changes on one prop: settings for all material slots, settings for single slots
/// (which replace the all-slot ones there), and the physics surface. Its text form is what
/// <see cref="SurfaceState"/> syncs and saves.
/// </summary>
public sealed class SurfaceDocument
{
	/// <summary>The highest material slot accepted.</summary>
	public const int MaxSlot = 63;

	/// <summary>The longest look text read. Every slot set in full stays well under it.</summary>
	public const int MaxLook = 32768;

	/// <summary>The settings for every slot without its own.</summary>
	public SurfaceSettings All { get; set; } = new();

	readonly Dictionary<int, SurfaceSettings> slots = new();

	public Dictionary<int, SurfaceSettings> Slots => slots;

	/// <summary>The surface the prop's colliders take, "" for none set.</summary>
	public string Surface { get; set; } = "";

	/// <summary>The surface the colliders had before Surface set one, "" for the model's own.</summary>
	public string OriginalSurface { get; set; } = "";

	public bool IsEmpty() => All.IsNeutral() && Slots.Count == 0 && Surface == "";

	public SurfaceSettings For( int slot ) => Slots.TryGetValue( slot, out var settings ) ? settings : All;

	/// <summary>Set one slot, or all slots when <paramref name="slot"/> is below 0 (clearing single ones).</summary>
	public void Set( int slot, SurfaceSettings settings )
	{
		if ( slot < 0 )
		{
			All = settings;
			Slots.Clear();
			return;
		}

		if ( slot > MaxSlot ) return;
		if ( settings.IsNeutral() && All.IsNeutral() ) Slots.Remove( slot );
		else Slots[slot] = settings;
	}

	public string Write()
	{
		if ( IsEmpty() ) return "";

		var node = new JsonObject();
		if ( !All.IsNeutral() ) node["all"] = All.ToNode();
		if ( Slots.Count > 0 )
		{
			var entries = new JsonObject();
			foreach ( var slot in Slots.Keys.OrderBy( x => x ) ) entries[slot.ToString()] = Slots[slot].ToNode();
			node["slots"] = entries;
		}
		if ( Surface != "" )
		{
			node["surface"] = Surface;
			if ( OriginalSurface != "" ) node["was"] = OriginalSurface;
		}
		return node.ToJsonString();
	}

	/// <summary>
	/// Read a look. The text may come from anyone (a paste, a save), so unreadable or overlong text is
	/// no look, and every value is held within <see cref="SurfaceRanges.Hard"/>.
	/// </summary>
	public static SurfaceDocument Read( string text )
	{
		if ( text is null || text.Length > MaxLook ) return new SurfaceDocument();

		// Duplicate keys only throw on first access, so the whole read is guarded.
		try { return Unpack( SurfaceText.Parse( text ) ); }
		catch ( Exception ) { return new SurfaceDocument(); }
	}

	static SurfaceDocument Unpack( JsonObject node )
	{
		var document = new SurfaceDocument();
		if ( node is null ) return document;

		var hard = SurfaceRanges.Hard();
		if ( node["all"] is JsonObject all ) document.All = SurfaceSettings.From( all ).Clamp( hard );
		if ( node["slots"] is JsonObject entries )
		{
			for ( var slot = 0; slot <= MaxSlot; slot++ )
				if ( entries[slot.ToString()] is JsonObject entry ) document.Slots[slot] = SurfaceSettings.From( entry ).Clamp( hard );
		}
		document.Surface = SurfaceText.Path( SurfaceText.Get( node, "surface" ) );
		document.OriginalSurface = SurfaceText.Path( SurfaceText.Get( node, "was" ) );
		return document;
	}
}
