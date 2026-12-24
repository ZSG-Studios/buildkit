/// <summary>
/// The help text of every built-in Circuit part and the door hardware, in plain English. The
/// entries are generated from tools/CircuitHelp/Help.txt. Parts from other addons have none.
/// </summary>
public static class CircuitHelpText
{
	public static IReadOnlyList<CircuitHelpEntry> All()
	{
		var list = new List<CircuitHelpEntry>();
		CircuitHelpTextMath.Add( list );
		CircuitHelpTextLogic.Add( list );
		CircuitHelpTextValues.Add( list );
		CircuitHelpTextControls.Add( list );
		CircuitHelpTextWorld.Add( list );
		return list;
	}

	public static IReadOnlyList<CircuitHelpTopic> Topics()
	{
		var list = new List<CircuitHelpTopic>();
		CircuitHelpTextTopics.Add( list );
		return list;
	}

	// Built once per script load: tooltips ask every frame.
	static readonly Dictionary<string, CircuitHelpEntry> byId = new();

	/// <summary>The entry for a catalog id, or null.</summary>
	public static CircuitHelpEntry Find( string catalogId )
	{
		if ( string.IsNullOrEmpty( catalogId ) ) return null;
		if ( byId.Count == 0 )
		{
			foreach ( var entry in All() ) byId[entry.Id] = entry;
		}

		return byId.TryGetValue( catalogId, out var found ) ? found : null;
	}
}
