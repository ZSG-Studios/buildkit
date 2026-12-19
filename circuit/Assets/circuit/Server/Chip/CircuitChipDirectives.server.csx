//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// Reads directive lines into a <see cref="CircuitChipProgram"/>: @name, @inputs, @outputs,
/// @persist, @trigger and @strict (@model and @autoupdate are accepted and ignored). Variable
/// lists look like "A B:number [X Y]:vector On:bool"; a name without a type is a number.
/// </summary>
public static class CircuitChipDirectives
{
	/// <summary>
	/// Reads one directive token into <paramref name="program"/>.
	/// </summary>
	public static void Read( CircuitChipProgram program, CircuitChipToken directive, string file )
	{
		var where = CircuitChipNode.At( CircuitChipNodeKind.Block, directive, file );

		switch ( directive.Text )
		{
			case "name":
				program.Name = directive.Value.Length > 64 ? directive.Value.Substring( 0, 64 ) : directive.Value;
				return;
			case "inputs":
				Variables( program.Inputs, directive, where, true );
				return;
			case "outputs":
				Variables( program.Outputs, directive, where, true );
				return;
			case "persist":
				Variables( program.Persist, directive, where, false );
				return;
			case "trigger":
				Trigger( program, directive, where );
				return;
			case "strict":
				program.Strict = true;
				return;
			case "model":
			case "autoupdate":
				return;
			default:
				throw CircuitChipCompileError.At( where, $"Unknown directive '@{directive.Text}'" );
		}
	}

	static void Variables( List<CircuitChipDeclaration> list, CircuitChipToken directive, CircuitChipNode where, bool port )
	{
		var lexed = CircuitChipLexer.Lex( directive.Value );
		if ( !lexed.Ok ) throw CircuitChipCompileError.At( where, $"@{directive.Text}: {lexed.Diagnostics[0].Message}" );

		var tokens = new CircuitChipTokenStream( lexed.Tokens, where.File );
		while ( !tokens.AtEnd )
		{
			var names = new List<string>();
			if ( tokens.Accept( "[" ) )
			{
				while ( tokens.Is( CircuitChipTokenKind.Variable ) ) names.Add( tokens.Next().Text );
				if ( !tokens.Accept( "]" ) || names.Count == 0 ) throw CircuitChipCompileError.At( where, $"@{directive.Text}: expected variable names in [ ]" );
			}
			else if ( tokens.Is( CircuitChipTokenKind.Variable ) )
			{
				names.Add( tokens.Next().Text );
			}
			else
			{
				throw CircuitChipCompileError.At( where, $"@{directive.Text}: expected a variable name (starting with a capital letter), got {tokens.Current}" );
			}

			var typeName = "number";
			if ( tokens.Accept( ":" ) )
			{
				if ( !tokens.Is( CircuitChipTokenKind.Identifier ) ) throw CircuitChipCompileError.At( where, $"@{directive.Text}: expected a type after ':'" );
				typeName = tokens.Next().Text;
			}

			var isBool = port && typeName == "bool";
			var type = isBool ? CircuitChipType.Number : CircuitChipTypes.Parse( typeName );
			if ( type is null || type == CircuitChipType.Void ) throw CircuitChipCompileError.At( where, $"@{directive.Text}: unknown type '{typeName}'" );

			foreach ( var name in names )
			{
				if ( !CircuitChipPortSpec.IsName( name ) ) throw CircuitChipCompileError.At( where, $"@{directive.Text}: '{name}' isn't a valid name" );
				if ( list.Any( x => x.Name == name ) ) throw CircuitChipCompileError.At( where, $"@{directive.Text}: '{name}' is declared twice" );

				list.Add( new CircuitChipDeclaration
				{
					Name = name,
					Type = type.Value,
					Port = isBool ? CircuitType.Bool : CircuitChipTypes.Port( type.Value ),
					Where = where
				} );
			}
		}
	}

	static void Trigger( CircuitChipProgram program, CircuitChipToken directive, CircuitChipNode where )
	{
		var words = directive.Value.Split( ' ', StringSplitOptions.RemoveEmptyEntries );
		program.Triggers.Clear();

		if ( words.Length == 1 && words[0] == "all" )
		{
			program.TriggerAll = true;
			return;
		}

		program.TriggerAll = false;
		if ( words.Length == 1 && words[0] == "none" ) return;

		foreach ( var word in words )
		{
			if ( !CircuitChipPortSpec.IsName( word ) ) throw CircuitChipCompileError.At( where, $"@trigger: expected all, none or input names, got '{word}'" );
			program.Triggers.Add( word );
		}
	}
}
