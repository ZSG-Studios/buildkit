# Finds tuple types where the script host can't load them: in a field, property, parameter or return type, or a base
# type. One of them stops every script from loading, and the engine's error often names other files ("attempting to
# implement an inaccessible interface"). Tuples inside a method, local functions included, are fine.
# Dot-source it, then Find-TupleTypes <files>. Gives File, Line and Text for each.
if ( -not ( 'BuildkitTupleTypes' -as [type] ) ) {
	Add-Type -TypeDefinition @'
using System.Collections.Generic;
using System.Text.RegularExpressions;

public static class BuildkitTupleTypes
{
	// Text and comments become blanks of the same length, so every position stays the same.
	static readonly Regex Quiet = new Regex( @"/\*[\s\S]*?\*/|//[^\r\n]*|""""""[\s\S]*?""""""|(?:@\$?|\$@)""(?:""""|[^""])*""|""(?:\\.|[^""\\\r\n])*""|'(?:\\.|[^'\\\r\n])+'|(?m:^[ \t]*\#[^\r\n]*)" );
	static readonly Regex TypeWord = new Regex( @"\b(?:class|struct|interface|record|delegate)\b" );
	static readonly Regex Attributes = new Regex( @"^(?:\s*\[(?:[^\[\]]|\[[^\[\]]*\])*\])+" );
	static readonly Regex Chained = new Regex( @"\)\s*:\s*(?:base|this)\s*\([\s\S]*$" );
	static readonly Regex Tuple = new Regex( @"(?:^|[<,(]|\b(?:public|private|protected|internal|static|readonly|virtual|override|abstract|sealed|async|new|required|volatile|partial|extern|unsafe|event|delegate|in|out|ref|params|this)\b)\s*(\(\s*[\w(][^;{}]*?,)" );

	static string Blank( Match m ) { return Regex.Replace( m.Value, @"[^\r\n]", " " ); }

	class Level { public bool Type; public bool Skip; public int Start; public int Nest; }

	public static int[] Find( string source )
	{
		var text = Quiet.Replace( source, Blank );
		var found = new List<int>();
		var levels = new Stack<Level>();
		var now = new Level { Type = true };
		var top = now;
		for ( var i = 0; i < text.Length; i++ )
		{
			var c = text[i];
			if ( c == '(' || c == '[' ) now.Nest++;
			else if ( c == ')' || c == ']' ) now.Nest--;
			else if ( c == '{' )
			{
				var type = false;
				if ( now.Type && !now.Skip && now.Nest == 0 )
				{
					var head = text.Substring( now.Start, i - now.Start );
					type = TypeWord.IsMatch( head );
					Look( text, now.Start, i, now == top, found );
				}
				levels.Push( now );
				now = new Level { Type = type, Start = i + 1 };
			}
			else if ( c == '}' )
			{
				if ( levels.Count == 0 ) continue;
				now = levels.Pop();
				if ( !now.Skip && now.Nest == 0 ) now.Start = i + 1;
			}
			else if ( c == ';' && now.Nest == 0 )
			{
				if ( now.Type && !now.Skip ) Look( text, now.Start, i, now == top, found );
				now.Skip = false;
				now.Start = i + 1;
			}
			else if ( c == '=' && now.Nest == 0 && now.Type && !now.Skip )
			{
				Look( text, now.Start, i, now == top, found );
				now.Skip = true;
			}
		}
		return found.ToArray();
	}

	static void Look( string text, int start, int end, bool top, List<int> found )
	{
		var head = text.Substring( start, end - start );
		// Outside a type there are statements too; only a type's own declaration counts there.
		if ( top && !TypeWord.IsMatch( head ) ) return;
		var skip = Attributes.Match( head ).Length;
		head = Chained.Replace( head.Substring( skip ), ")" );
		var hit = Tuple.Match( head );
		if ( hit.Success ) found.Add( start + skip + hit.Groups[1].Index );
	}
}
'@
}

function Find-TupleTypes( [string[]] $Files ) {
	foreach ( $file in $Files ) {
		$text = [IO.File]::ReadAllText( $file )
		foreach ( $at in [BuildkitTupleTypes]::Find( $text ) ) {
			$line = $text.Substring( 0, $at ).Split( "`n" ).Length
			[pscustomobject] @{ File = $file; Line = $line; Text = $text.Split( "`n" )[$line - 1].Trim() }
		}
	}
}