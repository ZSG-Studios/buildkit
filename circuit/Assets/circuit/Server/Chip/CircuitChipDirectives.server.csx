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
		var read = CircuitChipPortScan.ReadList( directive.Value );
		if ( read.Error is not null ) throw CircuitChipCompileError.At( where, $"@{directive.Text}: {read.Error}" );

		foreach ( var entry in read.Entries )
		{
			var name = entry.Name;
			var isBool = port && entry.TypeName == "bool";
			var type = isBool ? CircuitChipType.Number : CircuitChipTypes.Parse( entry.TypeName );
			if ( type is null || type == CircuitChipType.Void ) throw CircuitChipCompileError.At( where, $"@{directive.Text}: unknown type '{entry.TypeName}'" );
			if ( !CircuitChipPortSpec.IsName( name ) ) throw CircuitChipCompileError.At( where, $"@{directive.Text}: '{name}' isn't a valid name" );
			// Port ids ignore case, so two ports differing only in case would become one.
			var same = port ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
			if ( list.Any( x => string.Equals( x.Name, name, same ) ) ) throw CircuitChipCompileError.At( where, $"@{directive.Text}: '{name}' is declared twice" );

			list.Add( new CircuitChipDeclaration
			{
				Name = name,
				Type = type.Value,
				Port = isBool ? CircuitType.Bool : CircuitChipTypes.Port( type.Value ),
				Where = where
			} );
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
