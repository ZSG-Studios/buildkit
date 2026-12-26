/// <summary>
/// The one place a wire's colour comes from, for the markers, the lines in the world and the sheet: its
/// paint (1 to 9), or for an Automatic wire (0) the colour of the kind of value its output carries. Everything
/// here reads synced data only, so every player sees the same.
/// </summary>
public static class CircuitWireColour
{
	const int Kinds = 10;

	/// <summary>Tones run from 0 to one below this: batch lines by tone.</summary>
	public const int Tones = Kinds + 8;

	/// <summary>Automatic from an output whose kind changes with what arrives.</summary>
	public const int Unknown = 0;

	/// <summary>A port without a wire.</summary>
	public static readonly Color Neutral = "#9aa3ad";

	public static int Tone( int paint, CircuitType kind ) => paint is >= 1 and <= 9 ? paint : Kinds + (int)kind;

	public static int Tone( int paint, CircuitComponent source, string output )
	{
		if ( paint is >= 1 and <= 9 ) return paint;
		// An If or a Select passes on whatever arrives: the host syncs the kind it carries now.
		var kind = source.IsValid() ? source.CarriedKind( output ) : null;
		return kind.HasValue ? Tone( 0, kind.Value ) : Unknown;
	}

	public static Color Colour( int tone ) =>
		tone is >= 1 and <= 9 ? CircuitRoute.Colour( tone )
		: tone >= Kinds && tone < Tones ? CircuitPortPick.SignalColour( (CircuitType)(tone - Kinds) )
		: CircuitLook.Accent;

	/// <summary>An unwired port stays neutral, whatever kind it takes.</summary>
	public static Color Kind( CircuitType kind ) => Neutral;

	/// <summary>
	/// The colour of each wire at a port of a part, in the order of the part's wire list; empty for an
	/// unwired one. <paramref name="into"/> is cleared first.
	/// </summary>
	public static void Wires( CircuitComponent part, CircuitPort port, List<Color> into )
	{
		into.Clear();
		if ( !part.IsValid() || port is null ) return;
		var ends = new List<CircuitWireEnd>();
		CircuitWireEnds.Parse( part.WireEnds, port.IsInput, ends );
		Wires( part, port, ends, into );
	}

	/// <summary>The same with the part's <paramref name="ends"/> on the port's side already read, for a caller that asks for every port.</summary>
	public static void Wires( CircuitComponent part, CircuitPort port, List<CircuitWireEnd> ends, List<Color> into )
	{
		into.Clear();
		if ( !part.IsValid() || port is null ) return;
		var ink = new CircuitWireInk();
		for ( var i = 0; i < ends.Count; i++ )
		{
			if ( ends[i].Port != port.Id || !Guid.TryParse( ends[i].OtherId, out var id ) ) continue;
			var other = CircuitWireRegistry.Find( id )?.GetComponent<CircuitComponent>();
			// Paints are kept on the target, in the order of its incoming wires.
			var target = port.IsInput ? part : other;
			var paint = 0;
			if ( target.IsValid() && !string.IsNullOrEmpty( target.WirePaints ) )
			{
				var incoming = new List<CircuitWireEnd>();
				CircuitWireEnds.Parse( target.WireEnds, true, incoming );
				ink.Read( target.WirePaints, true );
				var at = port.IsInput ? i : incoming.FindIndex( x => x.Port == ends[i].OtherPort && x.OtherPort == port.Id &&
					Guid.TryParse( x.OtherId, out var from ) && from == part.GameObject.Id );
				if ( at >= 0 && ink.Sources.Count == incoming.Count ) paint = ink.Sources[at].Paint;
			}
			into.Add( Colour( port.IsInput ? Tone( paint, other, ends[i].OtherPort ) : Tone( paint, part, port.Id ) ) );
		}
	}
}
