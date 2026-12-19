//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// Parses Chip expressions by precedence, lowest first: ternary (A ? B : C) and A ?: B, then
/// | ||, & &&, |||, ^^, &&&, == !=, &lt; &gt; &lt;= &gt;=, &lt;&lt; &gt;&gt;, + -, * / %, unary - ! +,
/// ^ (power, right to left), then method calls (A:f()), indexing (A[I, type]) and primaries.
/// </summary>
public sealed class CircuitChipExpressionParser
{
	static readonly string[][] levels =
	{
		new[] { "|", "||" },
		new[] { "&", "&&" },
		new[] { "|||" },
		new[] { "^^" },
		new[] { "&&&" },
		new[] { "==", "!=" },
		new[] { "<", ">", "<=", ">=" },
		new[] { "<<", ">>" },
		new[] { "+", "-" },
		new[] { "*", "/", "%" }
	};

	readonly CircuitChipTokenStream tokens;

	/// <summary>
	/// A parser reading from <paramref name="tokens"/>.
	/// </summary>
	public CircuitChipExpressionParser( CircuitChipTokenStream tokens )
	{
		this.tokens = tokens;
	}

	/// <summary>
	/// Parses one expression: A ? B : C, A ?: B, or a binary expression.
	/// </summary>
	public CircuitChipNode Parse()
	{
		tokens.Enter( 5 );

		try
		{
			var condition = Binary( 0 );

			if ( tokens.Is( "?:" ) )
			{
				var token = tokens.Next();
				var node = CircuitChipNode.At( CircuitChipNodeKind.Fallback, token, tokens.File );
				node.Children.Add( condition );
				node.Children.Add( Parse() );
				return node;
			}

			if ( tokens.Is( "?" ) )
			{
				var token = tokens.Next();
				var node = CircuitChipNode.At( CircuitChipNodeKind.Ternary, token, tokens.File );
				node.Children.Add( condition );
				node.Children.Add( Parse() );
				tokens.Expect( ":", "in A ? B : C" );
				node.Children.Add( Parse() );
				return node;
			}

			return condition;
		}
		finally
		{
			tokens.Leave( 5 );
		}
	}

	/// <summary>
	/// The precedence level of the operator at the current token, or -1 when it isn't a binary operator.
	/// </summary>
	int LevelHere()
	{
		var current = tokens.Current;
		if ( current.Kind != CircuitChipTokenKind.Operator ) return -1;

		for ( var level = 0; level < levels.Length; level++ )
		{
			if ( Array.IndexOf( levels[level], current.Text ) >= 0 ) return level;
		}

		return -1;
	}

	/// <summary>
	/// Binary operators of level <paramref name="min"/> or tighter, left to right (precedence climbing).
	/// </summary>
	CircuitChipNode Binary( int min )
	{
		var left = Unary();

		while ( true )
		{
			var level = LevelHere();
			if ( level < min ) return left;

			var token = tokens.Next();
			var node = CircuitChipNode.At( CircuitChipNodeKind.Binary, token, tokens.File );
			node.Op = token.Text;
			node.Children.Add( left );
			tokens.Enter( 1 );
			node.Children.Add( Binary( level + 1 ) );
			tokens.Leave( 1 );
			left = node;
		}
	}

	/// <summary>
	/// Prefix - ! +, then A ^ B (right to left, binding tighter than the prefix: -2^2 is -4).
	/// </summary>
	CircuitChipNode Unary()
	{
		var prefixes = new List<CircuitChipToken>();
		while ( tokens.Is( "-" ) || tokens.Is( "!" ) || tokens.Is( "+" ) )
		{
			prefixes.Add( tokens.Next() );
			if ( prefixes.Count > 32 ) throw tokens.Error( "Too many signs in a row" );
		}

		var node = Postfix();
		if ( tokens.Is( "^" ) )
		{
			var token = tokens.Next();
			var power = CircuitChipNode.At( CircuitChipNodeKind.Binary, token, tokens.File );
			power.Op = "^";
			power.Children.Add( node );
			tokens.Enter( 2 );
			power.Children.Add( Unary() );
			tokens.Leave( 2 );
			node = power;
		}

		for ( var i = prefixes.Count - 1; i >= 0; i-- )
		{
			var unary = CircuitChipNode.At( CircuitChipNodeKind.Unary, prefixes[i], tokens.File );
			unary.Op = prefixes[i].Text;
			unary.Children.Add( node );
			node = unary;
		}

		return node;
	}

	CircuitChipNode Postfix()
	{
		var node = Primary();

		while ( true )
		{
			if ( tokens.Is( ":" ) && tokens.Peek( 1 ).Kind == CircuitChipTokenKind.Identifier && tokens.Peek( 2 ).Is( "(" ) )
			{
				tokens.Next();
				var name = tokens.Next();
				var method = CircuitChipNode.At( CircuitChipNodeKind.Method, name, tokens.File );
				method.Text = name.Text;
				method.Children.Add( node );
				Arguments( method );
				node = method;
				continue;
			}

			if ( tokens.Is( "[" ) )
			{
				var open = tokens.Next();
				var index = CircuitChipNode.At( CircuitChipNodeKind.Index, open, tokens.File );
				index.Children.Add( node );
				index.Children.Add( Parse() );
				if ( tokens.Accept( "," ) ) index.TypeName = tokens.Expect( CircuitChipTokenKind.Identifier, "a type name" ).Text;
				tokens.Expect( "]", "to close the index" );
				node = index;
				continue;
			}

			return node;
		}
	}

	CircuitChipNode Primary()
	{
		var token = tokens.Current;

		switch ( token.Kind )
		{
			case CircuitChipTokenKind.Number:
			{
				tokens.Next();
				var node = CircuitChipNode.At( CircuitChipNodeKind.Number, token, tokens.File );
				node.Number = token.Number;
				return node;
			}

			case CircuitChipTokenKind.String:
			{
				tokens.Next();
				var node = CircuitChipNode.At( CircuitChipNodeKind.String, token, tokens.File );
				node.Text = token.Value;
				return node;
			}

			case CircuitChipTokenKind.Variable:
			{
				tokens.Next();
				var node = CircuitChipNode.At( CircuitChipNodeKind.Variable, token, tokens.File );
				node.Text = token.Text;
				return node;
			}

			case CircuitChipTokenKind.Identifier:
			{
				tokens.Next();
				if ( !tokens.Is( "(" ) ) throw CircuitChipCompileError.At( tokens.File, token, $"Expected '(' after function name '{token.Text}' (variables start with a capital letter)" );

				var node = CircuitChipNode.At( CircuitChipNodeKind.Call, token, tokens.File );
				node.Text = token.Text;
				Arguments( node );
				return node;
			}
		}

		if ( token.Is( "(" ) )
		{
			tokens.Next();
			var inner = Parse();
			tokens.Expect( ")", "to close the bracket" );
			return inner;
		}

		if ( token.Is( "$" ) || token.Is( "~" ) || token.Is( "->" ) )
		{
			tokens.Next();
			var name = tokens.Expect( CircuitChipTokenKind.Variable, $"a variable after '{token.Text}'" );
			var kind = token.Is( "$" ) ? CircuitChipNodeKind.Delta : token.Is( "~" ) ? CircuitChipNodeKind.Triggered : CircuitChipNodeKind.Wired;
			var node = CircuitChipNode.At( kind, token, tokens.File );
			node.Text = name.Text;
			return node;
		}

		throw tokens.Error( $"Expected a value, got {token}" );
	}

	void Arguments( CircuitChipNode call )
	{
		tokens.Expect( "(" );
		if ( tokens.Accept( ")" ) ) return;

		do
		{
			call.Children.Add( Parse() );
		}
		while ( tokens.Accept( "," ) );

		tokens.Expect( ")", "to close the argument list" );
	}
}
