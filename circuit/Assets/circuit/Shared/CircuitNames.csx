/// <summary>
/// The name a player should see for an object: a Circuit part by its tag or its title, anything else by
/// its own name without the owner's SteamID that placed objects carry in front. Objects keep their names.
/// Scripts can't look a phrase up, so a part's title is the plain English one the nameplates use.
/// </summary>
public static class CircuitNames
{
	// SteamID64s of personal accounts.
	const ulong FirstSteamId = 76561197960265728;
	const ulong LastSteamId = 76561202255233023;

	sealed class Named
	{
		public string Raw;
		public string Label;
		public string Text;
	}

	// Asked for as often as a value is read, so the text is only made again when a name or tag changes.
	static readonly Dictionary<Guid, Named> named = new();

	public static string Of( GameObject go )
	{
		if ( !go.IsValid() ) return "";
		var part = go.Components.Get<CircuitComponent>( FindMode.EverythingInSelf );
		var label = part.IsValid() ? part.WireLabel : null;
		var raw = go.Name;
		if ( named.TryGetValue( go.Id, out var known ) && known.Raw == raw && known.Label == label ) return known.Text;

		var text = !string.IsNullOrEmpty( label ) ? label : (part.IsValid() ? CircuitLooks.Metadata( part.CatalogId )?.Name : null) ?? Clean( raw );
		if ( named.Count >= 4096 ) named.Clear();
		named[go.Id] = new Named { Raw = raw, Label = label, Text = text };
		return text;
	}

	/// <summary>The name without a leading "[SteamID] ". Other brackets are part of a name.</summary>
	public static string Clean( string name )
	{
		if ( name is null ) return "";
		var end = name.Length > 1 && name[0] == '[' ? name.IndexOf( ']' ) : -1;
		if ( end < 0 || !ulong.TryParse( name.Substring( 1, end - 1 ), out var id ) || id < FirstSteamId || id > LastSteamId ) return name;
		var rest = name.Substring( end + 1 ).TrimStart();
		return rest.Length > 0 ? rest : name;
	}
}
