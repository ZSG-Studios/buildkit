public sealed class CircuitWireInkSource
{
	public Guid Source;
	public int Paint;
	public int Incoming;
}

/// <summary>Cache only ids and palette indices. Late sources and moving meshes resolve on every held draw.</summary>
public sealed class CircuitWireInk
{
	public readonly List<CircuitWireInkSource> Sources = new();
	string previous;
	string previousEnds;
	bool coloured;

	public void ReadTarget( CircuitComponent part, CircuitCableView view )
	{
		var painted = !string.IsNullOrEmpty( part.WirePaints );
		var countInputs = !painted && view.IsValid() && view.Paths.Count > 0;
		ReadRows( painted ? part.WirePaints : part.WireSources, painted, countInputs ? part.WireEnds : null );
	}

	public void Read( string value, bool painted ) => ReadRows( value, painted, null );

	void ReadRows( string value, bool painted, string ends )
	{
		if ( value == previous && painted == coloured && ends == previousEnds ) return;
		previousEnds = ends;
		previous = value;
		coloured = painted;
		Sources.Clear();
		if ( string.IsNullOrEmpty( value ) ) return;
		int first = 0;
		for ( int i = 0; i < CircuitWireEnds.Max && first < value.Length; i++ )
		{
			var last = value.IndexOf( ' ', first );
			if ( last < 0 ) last = value.Length;
			var begin = first;
			first = last + 1;
			var length = last - begin;
			int paint = 0;
			if ( painted )
			{
				if ( length != 34 || value[begin + 32] != ':' ) continue;
				paint = value[begin + 33] - '0';
				if ( paint < 0 || paint > 9 ) continue;
				length = 32;
			}
			if ( length != 32 && length != 36 ) continue;
			if ( Guid.TryParse( value.Substring( begin, length ), out var source ) && source != Guid.Empty )
				Sources.Add( new CircuitWireInkSource { Source = source, Paint = paint } );
		}

		// WireSources collapses parallel connections. Count each source/output/input triple once.
		// A bent sibling must not hide a straight wire feeding the same input.
		if ( string.IsNullOrEmpty( ends ) || Sources.Count == 0 ) return;
		var inputs = new List<CircuitWireEnd>();
		CircuitWireEnds.Parse( ends, true, inputs );
		if ( inputs.Count > CircuitWireEnds.Max ) return;
		var seen = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		foreach ( var input in inputs )
		{
			if ( string.IsNullOrEmpty( input.OtherPort ) || !Guid.TryParse( input.OtherId, out var id ) ||
				!seen.Add( $"{id:N}/{input.OtherPort}/{input.Port}" ) ) continue;
			foreach ( var row in Sources )
			{
				if ( row.Source != id ) continue;
				row.Incoming++;
				break;
			}
		}
	}
}
