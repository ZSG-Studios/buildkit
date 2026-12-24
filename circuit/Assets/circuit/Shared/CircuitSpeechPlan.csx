/// <summary>
/// Turns text into the clips the Speaker plays: a whole-word clip for a common word, otherwise
/// syllable pieces from simple English spelling rules. The clips are made by tools/Speech.
/// </summary>
public static class CircuitSpeechPlan
{
	/// <summary>The longest line a Speaker says.</summary>
	public const int MaxLength = 160;
	// One long word starts all its clips in one frame on every client, so words and lines are capped.
	public const int MaxWordLetters = 20;
	public const int MaxClips = 200;

	static readonly string vowels = " AA AE AH AO AW AY EH ER EY IH IY OW OY UH UW ";
	static readonly string[] small = new[] { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
		"eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen" };
	static readonly string[] tens = new[] { "", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety" };
	static readonly string[] letters = new[] { "EY", "B IY", "S IY", "D IY", "IY", "EH F", "JH IY", "EY CH", "AY", "JH EY", "K EY",
		"EH L", "EH M", "EH N", "OW", "P IY", "K Y UW", "AA R", "EH S", "T IY", "Y UW", "V IY", "D AH B AH L Y UW", "EH K S", "W AY", "Z IY" };

	// Spelling patterns, longest first at each position: letters, then their sounds.
	static readonly string[] rules = new[]
	{
		"tion", "SH AH N", "sion", "ZH AH N", "ture", "CH ER", "ough", "AO", "eigh", "EY", "igh", "AY", "tch", "CH", "dge", "JH",
		"ch", "CH", "sh", "SH", "th", "TH", "ph", "F", "wh", "W", "ck", "K", "ng", "NG", "qu", "K W", "gh", "",
		"ee", "IY", "ea", "IY", "oo", "UW", "ai", "EY", "ay", "EY", "oa", "OW", "oi", "OY", "oy", "OY", "ou", "AW", "ow", "OW",
		"au", "AO", "aw", "AO", "ie", "IY", "ue", "UW", "ew", "UW", "er", "ER", "ir", "ER", "ur", "ER", "ar", "AA R", "or", "AO R"
	};

	static readonly HashSet<string> words = new( (CircuitSpeechWords.All ?? "").Split( ' ', StringSplitOptions.RemoveEmptyEntries ) );

	static readonly Dictionary<string, float> lengths = ReadLengths();

	static Dictionary<string, float> ReadLengths()
	{
		var result = new Dictionary<string, float>();
		foreach ( var row in CircuitSpeechWords.Milliseconds )
		foreach ( var entry in row.Split( ' ', StringSplitOptions.RemoveEmptyEntries ) )
		{
			var colon = entry.IndexOf( ':' );
			result[entry.Substring( 0, colon )] = int.Parse( entry.Substring( colon + 1 ) ) / 1000f;
		}

		return result;
	}

	/// <summary>How long a clip lasts; 0 for a name with no clip.</summary>
	public static float Seconds( string clip ) => lengths.ContainsKey( clip ) ? lengths[clip] : 0;

	/// <summary>Printable text no longer than <see cref="MaxLength"/>; empty when there is nothing to say.</summary>
	public static string Clean( string text )
	{
		if ( string.IsNullOrWhiteSpace( text ) ) return "";
		var clean = new System.Text.StringBuilder();
		foreach ( var c in text )
		{
			if ( clean.Length >= MaxLength ) break;
			clean.Append( c >= ' ' && c < 127 ? c : ' ' );
		}

		return clean.ToString().Trim();
	}

	/// <summary>
	/// One entry per word: its clip names separated by spaces. "," and "." entries are pauses.
	/// </summary>
	public static List<string> Words( string text )
	{
		var result = new List<string>();
		var word = new System.Text.StringBuilder();
		var line = Clean( text ).ToLowerInvariant() + " ";
		for ( var i = 0; i < line.Length; i++ )
		{
			var c = line[i];
			if ( c >= 'a' && c <= 'z' ) { if ( word.Length < MaxWordLetters ) word.Append( c ); continue; }
			if ( c == '\'' ) continue;
			Say( result, word.ToString() );
			word.Clear();
			if ( c >= '0' && c <= '9' )
			{
				var end = i;
				while ( end < line.Length && line[end] >= '0' && line[end] <= '9' ) end++;
				Number( result, line.Substring( i, end - i ) );
				i = end - 1;
			}
			else if ( c == ',' || c == ';' || c == ':' ) Pause( result, "," );
			else if ( c == '.' || c == '!' || c == '?' ) Pause( result, "." );
			else if ( c == '%' ) Say( result, "percent" );
		}

		var clips = 0;
		for ( var i = 0; i < result.Count; i++ )
		{
			clips += result[i].Split( ' ' ).Length;
			if ( clips <= MaxClips ) continue;
			result.RemoveRange( i, result.Count - i );
			break;
		}

		return result;
	}

	static void Pause( List<string> result, string mark )
	{
		if ( result.Count > 0 && result[result.Count - 1] != "," && result[result.Count - 1] != "." ) result.Add( mark );
	}

	static void Number( List<string> result, string digits )
	{
		// Long numbers are read digit by digit.
		if ( digits.Length > 6 || (digits.Length > 1 && digits[0] == '0') )
		{
			foreach ( var d in digits ) Say( result, small[d - '0'] );
			return;
		}

		var value = int.Parse( digits );
		if ( value >= 1000 )
		{
			Hundreds( result, value / 1000 );
			Say( result, "thousand" );
			if ( value % 1000 == 0 ) return;
			value %= 1000;
		}

		Hundreds( result, value );
	}

	static void Hundreds( List<string> result, int value )
	{
		if ( value >= 100 )
		{
			Say( result, small[value / 100] );
			Say( result, "hundred" );
			if ( value % 100 == 0 ) return;
			value %= 100;
		}

		if ( value < 20 ) { Say( result, small[value] ); return; }
		Say( result, tens[value / 10] );
		if ( value % 10 != 0 ) Say( result, small[value % 10] );
	}

	static void Say( List<string> result, string word )
	{
		if ( word.Length == 0 ) return;
		if ( words.Contains( word ) ) { result.Add( "w_" + word ); return; }
		// A plural or third person of a known word keeps its clear clip.
		if ( word.Length > 2 && word.EndsWith( "s" ) && words.Contains( word.Substring( 0, word.Length - 1 ) ) )
		{
			result.Add( "w_" + word.Substring( 0, word.Length - 1 ) + " c_s" );
			return;
		}

		var spoken = word.IndexOfAny( new[] { 'a', 'e', 'i', 'o', 'u', 'y' } ) >= 0;
		if ( spoken && word.Length > 1 ) { result.Add( Pieces( Sounds( word ) ) ); return; }
		// Initials such as "tv" or "b" are spelled out.
		foreach ( var c in word ) result.Add( Pieces( new List<string>( letters[c - 'a'].Split( ' ' ) ) ) );
	}

	static bool Soft( char c ) => c == 'e' || c == 'i' || c == 'y';
	static bool Vowel( char c ) => c == 'a' || c == 'e' || c == 'i' || c == 'o' || c == 'u';

	/// <summary>A word's sounds by spelling. Good enough to be understood, not a dictionary.</summary>
	public static List<string> Sounds( string word )
	{
		var sounds = new List<string>();
		var length = word.Length;
		// A final e after a vowel and one consonant lengthens that vowel.
		var magic = length > 2 && word[length - 1] == 'e' && !Vowel( word[length - 2] ) && Vowel( word[length - 3] ) ? length - 3 : -1;
		var i = 0;
		if ( length > 2 && (word.StartsWith( "kn" ) || word.StartsWith( "wr" )) ) i = 1;
		while ( i < length )
		{
			var c = word[i];
			if ( i == magic )
			{
				Append( sounds, c == 'a' ? "EY" : c == 'e' ? "IY" : c == 'i' ? "AY" : c == 'o' ? "OW" : "UW" );
				i++;
				continue;
			}

			if ( i > 0 && i == length - 3 && word.Substring( i ) == "ing" ) { Append( sounds, "IH NG" ); break; }
			var matched = false;
			for ( var r = 0; r < rules.Length; r += 2 )
			{
				var pattern = rules[r];
				if ( i + pattern.Length > length || word.Substring( i, pattern.Length ) != pattern ) continue;
				// The vowel before a magic e is read by that rule instead.
				if ( magic >= i && magic < i + pattern.Length ) continue;
				Append( sounds, rules[r + 1] );
				i += pattern.Length;
				matched = true;
				break;
			}

			if ( matched ) continue;
			var next = i + 1 < length ? word[i + 1] : ' ';
			var last = i == length - 1;
			// Doubled consonants sound once.
			if ( !Vowel( c ) && next == c ) { i++; continue; }
			switch ( c )
			{
				case 'a': Append( sounds, last ? "AH" : "AE" ); break;
				case 'e': if ( !last || length <= 2 ) Append( sounds, "EH" ); break;
				case 'i': Append( sounds, last ? "IY" : "IH" ); break;
				case 'o': Append( sounds, last ? "OW" : "AA" ); break;
				case 'u': Append( sounds, "AH" ); break;
				case 'y': Append( sounds, i == 0 ? "Y" : last ? (length > 3 ? "IY" : "AY") : "IH" ); break;
				case 'c': Append( sounds, Soft( next ) ? "S" : "K" ); break;
				case 'g': Append( sounds, Soft( next ) ? "JH" : "G" ); break;
				case 'j': Append( sounds, "JH" ); break;
				case 'q': Append( sounds, "K" ); break;
				case 'x': Append( sounds, "K S" ); break;
				case 'h': Append( sounds, "HH" ); break;
				case 's': Append( sounds, last && i > 0 && "bdglmnrvy".IndexOf( word[i - 1] ) >= 0 ? "Z" : "S" ); break;
				default: Append( sounds, c.ToString().ToUpperInvariant() ); break;
			}

			i++;
		}

		return sounds;
	}

	static void Append( List<string> sounds, string added )
	{
		foreach ( var sound in added.Split( ' ', StringSplitOptions.RemoveEmptyEntries ) ) sounds.Add( sound );
	}

	static bool IsVowel( List<string> sounds, int i ) => i < sounds.Count && vowels.Contains( " " + sounds[i] + " " );

	// A vowel is two halves, each carrying the consonant beside it, so words join mid vowel.
	static string Pieces( List<string> sounds )
	{
		var clips = new List<string>();
		for ( var i = 0; i < sounds.Count; i++ )
		{
			var sound = sounds[i].ToLowerInvariant();
			if ( IsVowel( sounds, i ) )
			{
				clips.Add( "h_" + sound );
			}
			else if ( IsVowel( sounds, i + 1 ) )
			{
				sound = sounds[i + 1].ToLowerInvariant();
				clips.Add( "o_" + sounds[i].ToLowerInvariant() + "_" + sound );
				i++;
			}
			else
			{
				clips.Add( "c_" + sound );
				continue;
			}

			// The second half takes a following consonant unless that one starts the next syllable.
			if ( i + 1 < sounds.Count && !IsVowel( sounds, i + 1 ) && !IsVowel( sounds, i + 2 ) )
			{
				clips.Add( "r_" + sound + "_" + sounds[i + 1].ToLowerInvariant() );
				i++;
			}
			else clips.Add( "t_" + sound );
		}

		return string.Join( " ", clips );
	}
}
