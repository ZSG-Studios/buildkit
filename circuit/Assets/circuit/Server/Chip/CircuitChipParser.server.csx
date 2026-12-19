//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// Parses one Chip source file into a <see cref="CircuitChipProgram"/>: the directives at the
/// top (<see cref="CircuitChipDirectives"/>), then statements. Stops at the first syntax error,
/// which it reports with its line and column.
/// </summary>
public sealed class CircuitChipParser
{
	readonly CircuitChipTokenStream tokens;
	readonly CircuitChipExpressionParser expressions;
	readonly string file;

	/// <summary>
	/// The message for a program whose nesting ran the host out of call depth.
	/// </summary>
	public const string TooDeep = "The program is nested too deeply";

	/// <summary>
	/// What to report for an unexpected exception while compiling: <see cref="TooDeep"/> when the
	/// host ran out of call depth, otherwise the exception's message.
	/// </summary>
	public static string Problem( Exception exception )
	{
		var message = exception?.Message ?? "";
		return message.Contains( "nested", StringComparison.OrdinalIgnoreCase ) ? TooDeep : "Internal compiler error: " + message;
	}

	CircuitChipParser( List<CircuitChipToken> list, string file )
	{
		this.file = file ?? "";
		tokens = new CircuitChipTokenStream( list, this.file );
		expressions = new CircuitChipExpressionParser( tokens );
	}

	/// <summary>
	/// Parses <paramref name="source"/>. Problems go into <paramref name="diagnostics"/>; the
	/// result is null when there were any.
	/// </summary>
	public static CircuitChipProgram Parse( string source, string file, List<CircuitChipDiagnostic> diagnostics )
	{
		var lexed = CircuitChipLexer.Lex( source, file );
		if ( !lexed.Ok )
		{
			diagnostics.AddRange( lexed.Diagnostics );
			return null;
		}

		var parser = new CircuitChipParser( lexed.Tokens, file );
		try
		{
			return parser.Program();
		}
		catch ( CircuitChipCompileError error )
		{
			diagnostics.Add( error.Diagnostic );
			return null;
		}
		catch ( Exception exception )
		{
			var at = parser.tokens.Current;
			diagnostics.Add( CircuitChipDiagnostic.At( file ?? "", at.Line, at.Column, Problem( exception ) ) );
			return null;
		}
	}

	CircuitChipProgram Program()
	{
		var program = new CircuitChipProgram { File = file };
		while ( tokens.Is( CircuitChipTokenKind.Directive ) ) CircuitChipDirectives.Read( program, tokens.Next(), file );

		var root = CircuitChipNode.At( CircuitChipNodeKind.Block, tokens.Current, file );
		while ( !tokens.AtEnd )
		{
			if ( Separator() ) continue;

			if ( tokens.Is( CircuitChipTokenKind.Directive ) ) throw tokens.Error( "Directives must come before any code" );
			root.Children.Add( Statement( true ) );
		}

		program.Root = root;
		return program;
	}

	bool Separator() => tokens.Accept( "," ) || tokens.Accept( ";" );

	CircuitChipNode Block()
	{
		var open = tokens.Expect( "{", "to start a block" );
		var block = CircuitChipNode.At( CircuitChipNodeKind.Block, open, file );

		tokens.Enter( 3 );

		while ( !tokens.Is( "}" ) )
		{
			if ( tokens.AtEnd ) throw CircuitChipCompileError.At( file, open, "This '{' is never closed" );
			if ( Separator() ) continue;

			block.Children.Add( Statement( false ) );
		}

		tokens.Leave( 3 );
		tokens.Expect( "}" );
		return block;
	}

	CircuitChipNode Statement( bool topLevel )
	{
		var token = tokens.Current;

		if ( token.Kind == CircuitChipTokenKind.Include )
		{
			tokens.Next();
			var node = CircuitChipNode.At( CircuitChipNodeKind.Include, token, file );
			node.Text = token.Value;
			return node;
		}

		if ( token.Kind == CircuitChipTokenKind.Keyword )
		{
			switch ( token.Text )
			{
				case "if": return If();
				case "while": return While();
				case "do": return DoWhile();
				case "for": return For();
				case "foreach": return Foreach();
				case "switch": return Switch();
				case "break": return Simple( CircuitChipNodeKind.Break );
				case "continue": return Simple( CircuitChipNodeKind.Continue );
				case "return": return Return();
				case "local": return Local();
				case "function":
					if ( !topLevel ) throw tokens.Error( "Functions can only be declared at the top level" );
					return Function();
				case "event":
					if ( !topLevel ) throw tokens.Error( "Events can only be declared at the top level" );
					return Event();
				default: throw tokens.Error( $"Unexpected '{token.Text}'" );
			}
		}

		if ( token.Kind == CircuitChipTokenKind.Variable )
		{
			var next = tokens.Peek( 1 );
			if ( next.Is( "=" ) || next.Is( "+=" ) || next.Is( "-=" ) || next.Is( "*=" ) || next.Is( "/=" ) || next.Is( "%=" ) || next.Is( "^=" ) ) return Assignment();
			if ( next.Is( "++" ) || next.Is( "--" ) )
			{
				tokens.Next();
				var op = tokens.Next();
				var node = CircuitChipNode.At( CircuitChipNodeKind.Increment, token, file );
				node.Text = token.Text;
				node.Op = op.Text;
				return node;
			}
		}

		var expression = expressions.Parse();
		if ( expression.Kind == CircuitChipNodeKind.Index && tokens.Is( "=" ) )
		{
			tokens.Next();
			var assign = CircuitChipNode.At( CircuitChipNodeKind.IndexAssign, token, file );
			assign.TypeName = expression.TypeName;
			assign.Children.Add( expression.Child( 0 ) );
			assign.Children.Add( expression.Child( 1 ) );
			assign.Children.Add( expressions.Parse() );
			return assign;
		}

		var statement = CircuitChipNode.At( CircuitChipNodeKind.Expression, token, file );
		statement.Children.Add( expression );
		return statement;
	}

	CircuitChipNode Simple( CircuitChipNodeKind kind ) => CircuitChipNode.At( kind, tokens.Next(), file );

	CircuitChipNode Assignment()
	{
		var name = tokens.Next();
		var op = tokens.Next();
		var node = CircuitChipNode.At( CircuitChipNodeKind.Assign, name, file );
		node.Text = name.Text;
		node.Op = op.Text;

		// A = B = 0 assigns right to left.
		if ( op.Text == "=" && tokens.Is( CircuitChipTokenKind.Variable ) && tokens.Peek( 1 ).Is( "=" ) )
		{
			var inner = Assignment();
			var block = CircuitChipNode.At( CircuitChipNodeKind.Block, name, file );
			var read = CircuitChipNode.At( CircuitChipNodeKind.Variable, name, file );
			read.Text = inner.Text;
			node.Children.Add( read );
			block.Children.Add( inner );
			block.Children.Add( node );
			return block;
		}

		node.Children.Add( expressions.Parse() );
		return node;
	}

	CircuitChipNode Local()
	{
		var keyword = tokens.Next();
		var name = tokens.Expect( CircuitChipTokenKind.Variable, "a variable name after 'local'" );
		tokens.Expect( "=", "after the local variable's name" );

		var node = CircuitChipNode.At( CircuitChipNodeKind.Local, keyword, file );
		node.Text = name.Text;
		node.Children.Add( expressions.Parse() );
		return node;
	}

	CircuitChipNode Condition()
	{
		tokens.Expect( "(" );
		var condition = expressions.Parse();
		tokens.Expect( ")", "after the condition" );
		return condition;
	}

	CircuitChipNode If()
	{
		var node = CircuitChipNode.At( CircuitChipNodeKind.If, tokens.Next(), file );
		node.Children.Add( Condition() );
		node.Children.Add( Block() );

		while ( tokens.Accept( "elseif" ) )
		{
			node.Children.Add( Condition() );
			node.Children.Add( Block() );
		}

		if ( tokens.Accept( "else" ) )
		{
			if ( tokens.Is( "if" ) ) throw tokens.Error( "Use 'elseif', not 'else if'" );
			node.Children.Add( Block() );
		}

		return node;
	}

	CircuitChipNode While()
	{
		var node = CircuitChipNode.At( CircuitChipNodeKind.While, tokens.Next(), file );
		node.Children.Add( Condition() );
		node.Children.Add( Block() );
		return node;
	}

	CircuitChipNode DoWhile()
	{
		var node = CircuitChipNode.At( CircuitChipNodeKind.DoWhile, tokens.Next(), file );
		node.Children.Add( Block() );
		tokens.Expect( "while", "after a do block" );
		node.Children.Add( Condition() );
		return node;
	}

	CircuitChipNode For()
	{
		var node = CircuitChipNode.At( CircuitChipNodeKind.For, tokens.Next(), file );
		tokens.Expect( "(" );
		node.Text = tokens.Expect( CircuitChipTokenKind.Variable, "the loop variable" ).Text;
		tokens.Expect( "=", "after the loop variable" );
		node.Children.Add( expressions.Parse() );
		tokens.Expect( ",", "between the start and end of a for loop" );
		node.Children.Add( expressions.Parse() );
		node.Children.Add( tokens.Accept( "," ) ? expressions.Parse() : null );
		tokens.Expect( ")", "to close the for loop" );
		node.Children.Add( Block() );
		return node;
	}

	CircuitChipNode Foreach()
	{
		var node = CircuitChipNode.At( CircuitChipNodeKind.Foreach, tokens.Next(), file );
		tokens.Expect( "(" );
		node.Text = tokens.Expect( CircuitChipTokenKind.Variable, "the key variable" ).Text;
		if ( tokens.Accept( ":" ) ) node.TypeName = TypeName();
		tokens.Expect( ",", "between the key and value variables" );
		node.Text2 = tokens.Expect( CircuitChipTokenKind.Variable, "the value variable" ).Text;
		tokens.Expect( ":", "and the value's type (foreach (K, V:number = Array))" );
		node.TypeName2 = TypeName();
		tokens.Expect( "=", "before the collection" );
		node.Children.Add( expressions.Parse() );
		tokens.Expect( ")", "to close the foreach" );
		node.Children.Add( Block() );
		return node;
	}

	CircuitChipNode Switch()
	{
		var node = CircuitChipNode.At( CircuitChipNodeKind.Switch, tokens.Next(), file );
		node.Children.Add( Condition() );
		var open = tokens.Expect( "{", "to start the switch" );

		CircuitChipNode current = null;
		var hasDefault = false;
		while ( !tokens.Is( "}" ) )
		{
			if ( tokens.AtEnd ) throw CircuitChipCompileError.At( file, open, "This '{' is never closed" );
			if ( tokens.Is( ";" ) )
			{
				tokens.Next();
				continue;
			}

			if ( tokens.Is( "case" ) )
			{
				current = CircuitChipNode.At( CircuitChipNodeKind.Case, tokens.Next(), file );
				current.Children.Add( expressions.Parse() );
				tokens.Expect( ",", "after the case value" );
				current.Children.Add( CircuitChipNode.At( CircuitChipNodeKind.Block, tokens.Current, file ) );
				node.Children.Add( current );
				continue;
			}

			if ( tokens.Is( "default" ) )
			{
				if ( hasDefault ) throw tokens.Error( "A switch can only have one default" );
				hasDefault = true;
				current = CircuitChipNode.At( CircuitChipNodeKind.Default, tokens.Next(), file );
				tokens.Expect( ",", "after default" );
				current.Children.Add( CircuitChipNode.At( CircuitChipNodeKind.Block, tokens.Current, file ) );
				node.Children.Add( current );
				continue;
			}

			if ( current is null ) throw tokens.Error( "Expected 'case' or 'default' in the switch" );
			if ( tokens.Is( "," ) )
			{
				tokens.Next();
				continue;
			}

			current.Children[current.Children.Count - 1].Children.Add( Statement( false ) );
		}

		tokens.Expect( "}" );
		return node;
	}

	CircuitChipNode Return()
	{
		var keyword = tokens.Next();
		var node = CircuitChipNode.At( CircuitChipNodeKind.Return, keyword, file );

		var next = tokens.Current;
		var hasValue = next.Line == keyword.Line && !next.Is( "}" ) && !next.Is( "," ) && !next.Is( ";" )
			&& next.Kind != CircuitChipTokenKind.End && next.Kind != CircuitChipTokenKind.Keyword;
		if ( hasValue ) node.Children.Add( expressions.Parse() );
		return node;
	}

	CircuitChipNode Function()
	{
		var keyword = tokens.Next();
		var node = CircuitChipNode.At( CircuitChipNodeKind.Function, keyword, file );

		var first = tokens.Expect( CircuitChipTokenKind.Identifier, "a return type or function name" );
		node.TypeName = "void";
		var name = first;
		if ( tokens.Is( CircuitChipTokenKind.Identifier ) )
		{
			node.TypeName = first.Text;
			name = tokens.Next();
		}

		if ( tokens.Accept( ":" ) )
		{
			node.TypeName2 = name.Text;
			name = tokens.Expect( CircuitChipTokenKind.Identifier, "a method name after the type" );
		}

		node.Text = name.Text;

		Parameters( node );
		node.Children.Add( Block() );
		return node;
	}

	CircuitChipNode Event()
	{
		var keyword = tokens.Next();
		var node = CircuitChipNode.At( CircuitChipNodeKind.Event, keyword, file );
		node.Text = tokens.Expect( CircuitChipTokenKind.Identifier, "an event name" ).Text;
		Parameters( node );
		node.Children.Add( Block() );
		return node;
	}

	void Parameters( CircuitChipNode owner )
	{
		tokens.Expect( "(", "to start the parameters" );
		if ( tokens.Accept( ")" ) ) return;

		do
		{
			var group = new List<CircuitChipToken>();
			if ( tokens.Accept( "[" ) )
			{
				while ( !tokens.Is( "]" ) ) group.Add( tokens.Expect( CircuitChipTokenKind.Variable, "a parameter name" ) );
				tokens.Expect( "]" );
				if ( group.Count == 0 ) throw tokens.Error( "Expected parameter names in [ ]" );
			}
			else
			{
				group.Add( tokens.Expect( CircuitChipTokenKind.Variable, "a parameter name" ) );
			}

			var type = tokens.Accept( ":" ) ? TypeName() : "number";
			foreach ( var name in group )
			{
				var parameter = CircuitChipNode.At( CircuitChipNodeKind.Parameter, name, file );
				parameter.Text = name.Text;
				parameter.TypeName = type;
				owner.Params.Add( parameter );
			}
		}
		while ( tokens.Accept( "," ) );

		tokens.Expect( ")", "to close the parameters" );
	}

	string TypeName() => tokens.Expect( CircuitChipTokenKind.Identifier, "a type name" ).Text;
}
