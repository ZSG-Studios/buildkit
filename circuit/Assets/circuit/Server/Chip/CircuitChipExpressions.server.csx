//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// Compiles Chip expressions into typed closures: literals, variables (local or global),
/// operators (<see cref="CircuitChipOperators"/>), calls to user functions and library functions,
/// methods, indexing, and the E2 specials $X (change since the last run), ~X (this input caused
/// the run), ->X (this port is wired) and changed(Value).
/// </summary>
public sealed class CircuitChipExpressions
{
	readonly CircuitChipCompiler compiler;

	/// <summary>
	/// The expression compiler of <paramref name="compiler"/>.
	/// </summary>
	public CircuitChipExpressions( CircuitChipCompiler compiler )
	{
		this.compiler = compiler;
	}

	CircuitChipBody Body => compiler.Body;

	/// <summary>
	/// Compiles an expression that must give a value (not a void call).
	/// </summary>
	public CircuitChipExpr Value( CircuitChipNode node )
	{
		var expr = Compile( node );
		if ( expr.Type == CircuitChipType.Void ) throw CircuitChipCompileError.At( node, "This gives no value (it calls a void function)" );
		return expr;
	}

	/// <summary>
	/// Compiles an expression that must be of <paramref name="type"/>.
	/// </summary>
	public CircuitChipExpr Typed( CircuitChipNode node, CircuitChipType type, string what )
	{
		var expr = Value( node );
		if ( expr.Type != type ) throw CircuitChipCompileError.At( node, $"{what} must be a {CircuitChipTypes.Name( type )}, not a {CircuitChipTypes.Name( expr.Type )}" );
		return expr;
	}

	/// <summary>
	/// Compiles any expression, void calls included.
	/// </summary>
	public CircuitChipExpr Compile( CircuitChipNode node )
	{
		if ( node is null ) throw CircuitChipCompileError.At( node, "Expected a value" );

		compiler.Enter( node, 1 );
		try
		{
			return CompileNode( node );
		}
		finally
		{
			compiler.Leave( 1 );
		}
	}

	CircuitChipExpr CompileNode( CircuitChipNode node )
	{
		if ( node is null ) throw CircuitChipCompileError.At( node, "Expected a value" );

		switch ( node.Kind )
		{
			case CircuitChipNodeKind.Number:
			{
				object value = node.Number;
				return CircuitChipExpr.Of( CircuitChipType.Number, ( CircuitChipFrame f ) => value, node );
			}

			case CircuitChipNodeKind.String:
			{
				object value = node.Text;
				return CircuitChipExpr.Of( CircuitChipType.String, ( CircuitChipFrame f ) => value, node );
			}

			case CircuitChipNodeKind.Variable: return Read( node.Text, node );
			case CircuitChipNodeKind.Binary: return Binary( node );
			case CircuitChipNodeKind.Unary: return CircuitChipOperators.Unary( node.Op, Value( node.Child( 0 ) ), node );
			case CircuitChipNodeKind.Ternary: return Ternary( node );
			case CircuitChipNodeKind.Fallback: return Fallback( node );
			case CircuitChipNodeKind.Call: return Call( node );
			case CircuitChipNodeKind.Method: return Method( node );
			case CircuitChipNodeKind.Index: return Index( node );
			case CircuitChipNodeKind.Delta: return Delta( node );
			case CircuitChipNodeKind.Triggered: return Triggered( node );
			case CircuitChipNodeKind.Wired: return Wired( node );
			default: throw CircuitChipCompileError.At( node, "Expected a value" );
		}
	}

	/// <summary>
	/// Compiles a chain of binary operators (A + B + C …) walking down its left side in a loop,
	/// so long chains don't nest the compiler as deeply as they are long.
	/// </summary>
	CircuitChipExpr Binary( CircuitChipNode node )
	{
		var chain = new List<CircuitChipNode>();
		var left = node;
		while ( left is not null && left.Kind == CircuitChipNodeKind.Binary )
		{
			chain.Add( left );
			left = left.Child( 0 );
		}

		compiler.Enter( node, chain.Count );
		try
		{
			var result = Value( left );
			for ( var i = chain.Count - 1; i >= 0; i-- ) result = CircuitChipOperators.Binary( chain[i].Op, result, Value( chain[i].Child( 1 ) ), chain[i] );
			return result;
		}
		finally
		{
			compiler.Leave( chain.Count );
		}
	}

	/// <summary>
	/// Reads variable <paramref name="name"/>: a local in scope, else a global. Fails when there is neither.
	/// </summary>
	public CircuitChipExpr Read( string name, CircuitChipNode node )
	{
		var local = Body.Find( name );
		if ( local is not null )
		{
			var slot = local.Slot;
			return CircuitChipExpr.Of( local.Type, ( CircuitChipFrame f ) => f.Locals[slot], node );
		}

		var global = compiler.FindGlobal( name );
		if ( global is not null )
		{
			var slot = global.Slot;
			return CircuitChipExpr.Of( global.Type, ( CircuitChipFrame f ) => f.Runtime.Globals[slot], node );
		}

		throw CircuitChipCompileError.At( node, $"Variable '{name}' doesn't exist yet (assign it first, or declare it with @persist)" );
	}

	/// <summary>
	/// A writer for variable <paramref name="name"/> holding <paramref name="type"/>: a local in
	/// scope, else a global, else a new global. Fails on a type change or an input.
	/// </summary>
	public System.Action<CircuitChipFrame, object> Write( string name, CircuitChipType type, CircuitChipNode node )
	{
		if ( type == CircuitChipType.Void ) throw CircuitChipCompileError.At( node, "Can't assign nothing (a void call)" );

		var local = Body.Find( name );
		if ( local is not null )
		{
			if ( local.Type != type ) throw TypeChange( name, local.Type, type, node );

			var slot = local.Slot;
			return ( CircuitChipFrame f, object value ) => f.Locals[slot] = value;
		}

		var global = compiler.FindGlobal( name );
		if ( global is null )
		{
			if ( CircuitChipLexer.IsKeyword( name ) ) throw CircuitChipCompileError.At( node, $"'{name}' is a reserved word" );
			global = compiler.DeclareGlobal( name, type, CircuitChipGlobalKind.Plain, CircuitType.Number, node );
		}

		if ( global.Kind == CircuitChipGlobalKind.Input ) throw CircuitChipCompileError.At( node, $"'{name}' is an input; inputs can't be assigned" );
		if ( global.Type != type ) throw TypeChange( name, global.Type, type, node );

		var globalSlot = global.Slot;
		return ( CircuitChipFrame f, object value ) => f.Runtime.Globals[globalSlot] = value;
	}

	static CircuitChipCompileError TypeChange( string name, CircuitChipType was, CircuitChipType now, CircuitChipNode node )
	{
		return CircuitChipCompileError.At( node, $"'{name}' is a {CircuitChipTypes.Name( was )}; can't assign a {CircuitChipTypes.Name( now )} to it" );
	}

	CircuitChipExpr Ternary( CircuitChipNode node )
	{
		var condition = Value( node.Child( 0 ) ).Run;
		var yes = Value( node.Child( 1 ) );
		var no = Value( node.Child( 2 ) );
		if ( yes.Type != no.Type ) throw CircuitChipCompileError.At( node, $"Both sides of ? : must be the same type (got a {CircuitChipTypes.Name( yes.Type )} and a {CircuitChipTypes.Name( no.Type )})" );

		var a = yes.Run;
		var b = no.Run;
		return CircuitChipExpr.Of( yes.Type, ( CircuitChipFrame f ) => CircuitChipValues.IsTrue( condition( f ) ) ? a( f ) : b( f ), node );
	}

	CircuitChipExpr Fallback( CircuitChipNode node )
	{
		var first = Value( node.Child( 0 ) );
		var second = Value( node.Child( 1 ) );
		if ( first.Type != second.Type ) throw CircuitChipCompileError.At( node, "Both sides of ?: must be the same type" );

		var a = first.Run;
		var b = second.Run;
		return CircuitChipExpr.Of( first.Type, ( CircuitChipFrame f ) =>
		{
			var value = a( f );
			return CircuitChipValues.IsTrue( value ) ? value : b( f );
		}, node );
	}

	List<CircuitChipExpr> Arguments( CircuitChipNode node, int from )
	{
		var args = new List<CircuitChipExpr>();
		for ( var i = from; i < node.Children.Count; i++ ) args.Add( Value( node.Children[i] ) );
		return args;
	}

	static string Types( IEnumerable<CircuitChipExpr> args ) => string.Join( ", ", args.Select( x => CircuitChipTypes.Name( x.Type ) ) );

	CircuitChipExpr Call( CircuitChipNode node )
	{
		if ( node.Text == "changed" ) return Changed( node );

		var args = Arguments( node, 0 );
		var types = args.Select( x => x.Type ).ToList();

		var user = compiler.FindFunction( node.Text, types );
		if ( user is not null ) return UserCall( user, args, node, compiler.Frames );

		var function = compiler.Library.Find( CircuitChipType.Void, node.Text, types );
		if ( function is null )
		{
			if ( compiler.Library.Has( CircuitChipType.Void, node.Text ) ) throw CircuitChipCompileError.At( node, $"{node.Text}() doesn't take ({Types( args )})" );
			throw CircuitChipCompileError.At( node, CircuitChipLibrary.Removed( node.Text ) ?? $"There is no function '{node.Text}'" );
		}

		return LibraryCall( function, args, node );
	}

	CircuitChipExpr Method( CircuitChipNode node )
	{
		var receiver = Value( node.Child( 0 ) );
		var args = Arguments( node, 1 );
		var types = args.Select( x => x.Type ).ToList();

		var user = compiler.FindFunction( CircuitChipCompiler.MethodName( receiver.Type, node.Text ), new[] { receiver.Type }.Concat( types ) );
		if ( user is not null )
		{
			args.Insert( 0, receiver );
			return UserCall( user, args, node, compiler.Frames );
		}

		var function = compiler.Library.Find( receiver.Type, node.Text, types );
		if ( function is null )
		{
			var on = CircuitChipTypes.Name( receiver.Type );
			if ( compiler.Library.Has( receiver.Type, node.Text ) ) throw CircuitChipCompileError.At( node, $"{on}:{node.Text}() doesn't take ({Types( args )})" );
			throw CircuitChipCompileError.At( node, CircuitChipLibrary.Removed( node.Text ) ?? $"A {on} has no method '{node.Text}'" );
		}

		args.Insert( 0, receiver );
		return LibraryCall( function, args, node );
	}

	static CircuitChipExpr LibraryCall( CircuitChipFunction function, List<CircuitChipExpr> args, CircuitChipNode node )
	{
		var run = function.Run;
		var cost = function.Cost;
		var runs = args.Select( x => x.Run ).ToArray();
		var count = runs.Length;

		return CircuitChipExpr.Of( function.Returns, ( CircuitChipFrame f ) =>
		{
			var runtime = f.Runtime;
			runtime.Spend( cost );
			var values = new object[count];
			for ( var i = 0; i < count; i++ ) values[i] = runs[i]( f );
			return run( runtime, values );
		}, node );
	}

	static CircuitChipExpr UserCall( CircuitChipUserFunction function, List<CircuitChipExpr> args, CircuitChipNode node, int siteFrames )
	{
		var runs = args.Select( x => x.Run ).ToArray();
		var count = runs.Length;
		var returns = function.Returns;

		return CircuitChipExpr.Of( returns, ( CircuitChipFrame f ) =>
		{
			var runtime = f.Runtime;
			runtime.Spend( 2 );
			if ( runtime.Depth >= runtime.Policy.MaxCallDepth ) runtime.Fail( $"Too many nested function calls (more than {runtime.Policy.MaxCallDepth})" );

			// Script calls can only nest so deep, and going past that can't be caught: refuse a call
			// whose body could nest past the budget from here.
			var start = runtime.Frames + siteFrames + 2;
			if ( start + function.MaxFrames > CircuitChipRuntime.FrameBudget ) runtime.Fail( "Function calls are nested too deeply (too much recursion?)" );

			var frame = CircuitChipFrame.For( runtime, function.Slots );
			for ( var i = 0; i < count; i++ ) frame.Locals[i] = runs[i]( f );

			var line = runtime.Line;
			var file = runtime.File;
			var frames = runtime.Frames;
			runtime.Depth++;
			runtime.Frames = start;
			try
			{
				function.Body( frame );
			}
			finally
			{
				runtime.Depth--;
				runtime.Frames = frames;
				runtime.Line = line;
				runtime.File = file;
			}

			return returns == CircuitChipType.Void ? null : frame.Returned ?? CircuitChipValues.Default( returns );
		}, node );
	}

	CircuitChipExpr Changed( CircuitChipNode node )
	{
		if ( node.Children.Count != 1 ) throw CircuitChipCompileError.At( node, "changed() takes one value" );

		var value = Value( node.Child( 0 ) ).Run;
		var site = compiler.Site();
		return CircuitChipExpr.Of( CircuitChipType.Number, ( CircuitChipFrame f ) =>
		{
			var runtime = f.Runtime;
			runtime.Spend( 1 );
			var now = value( f );
			var seen = runtime.SiteSeen[site];
			var before = runtime.Sites[site];
			runtime.SiteSeen[site] = true;
			runtime.Sites[site] = now;
			return CircuitChipValues.Bool( !seen || !CircuitChipValues.Same( before, now ) );
		}, node );
	}

	/// <summary>
	/// The element type an index node names, checked; <paramref name="fallback"/> when it names none
	/// on an assignment (R[1] = 5 stores a number).
	/// </summary>
	public CircuitChipType IndexType( CircuitChipNode node, CircuitChipType fallback )
	{
		if ( node.TypeName.Length == 0 )
		{
			if ( fallback == CircuitChipType.Void ) throw CircuitChipCompileError.At( node, "Say which type to read: R[1, number], T[\"key\", string]" );
			return fallback;
		}

		var type = CircuitChipTypes.Parse( node.TypeName );
		if ( type is null || type == CircuitChipType.Void ) throw CircuitChipCompileError.At( node, $"Unknown type '{node.TypeName}'" );
		return type.Value;
	}

	CircuitChipExpr Index( CircuitChipNode node )
	{
		var collection = Value( node.Child( 0 ) );
		var index = Value( node.Child( 1 ) );
		var target = collection.Run;
		var at = index.Run;

		if ( collection.Type == CircuitChipType.String )
		{
			if ( index.Type != CircuitChipType.Number ) throw CircuitChipCompileError.At( node, "A string index must be a number" );
			if ( IndexType( node, CircuitChipType.String ) != CircuitChipType.String ) throw CircuitChipCompileError.At( node, "Indexing a string gives a string" );
			return CircuitChipExpr.Of( CircuitChipType.String, ( CircuitChipFrame f ) =>
			{
				var position = (double)at( f );
				return CircuitChipStringLib.Sub( (string)target( f ), position, position );
			}, node );
		}

		var type = IndexType( node, CircuitChipType.Void );

		if ( collection.Type == CircuitChipType.Array )
		{
			if ( index.Type != CircuitChipType.Number ) throw CircuitChipCompileError.At( node, "An array index must be a number" );
			return CircuitChipExpr.Of( type, ( CircuitChipFrame f ) =>
			{
				f.Runtime.Spend( 1 );
				return ((CircuitChipArray)target( f )).Get( (double)at( f ), type );
			}, node );
		}

		if ( collection.Type != CircuitChipType.Table ) throw CircuitChipCompileError.At( node, $"Can't index a {CircuitChipTypes.Name( collection.Type )}" );
		if ( index.Type != CircuitChipType.String && index.Type != CircuitChipType.Number ) throw CircuitChipCompileError.At( node, "A table key must be a string or a number" );

		return CircuitChipExpr.Of( type, ( CircuitChipFrame f ) =>
		{
			f.Runtime.Spend( 1 );
			return ((CircuitChipTable)target( f )).Get( CircuitChipValues.Text( at( f ) ), type );
		}, node );
	}

	CircuitChipExpr Delta( CircuitChipNode node )
	{
		var global = compiler.FindGlobal( node.Text );
		if ( global is null || global.Kind == CircuitChipGlobalKind.Plain || Body.Find( node.Text ) is not null )
			throw CircuitChipCompileError.At( node, $"${node.Text} needs an input, output or @persist variable" );
		if ( global.Type != CircuitChipType.Number ) throw CircuitChipCompileError.At( node, $"${node.Text} needs a number" );

		var slot = global.Slot;
		var previous = compiler.DeltaSlot( global );
		return CircuitChipExpr.Of( CircuitChipType.Number, ( CircuitChipFrame f ) =>
		{
			var runtime = f.Runtime;
			return (double)runtime.Globals[slot] - (double)runtime.Previous[previous];
		}, node );
	}

	CircuitChipExpr Triggered( CircuitChipNode node )
	{
		var global = compiler.FindGlobal( node.Text );
		if ( global is null || global.Kind != CircuitChipGlobalKind.Input ) throw CircuitChipCompileError.At( node, $"~{node.Text} needs an input" );

		var name = global.Name;
		return CircuitChipExpr.Of( CircuitChipType.Number, ( CircuitChipFrame f ) =>
			CircuitChipValues.Bool( string.Equals( f.Runtime.TriggerInput, name, StringComparison.OrdinalIgnoreCase ) ), node );
	}

	CircuitChipExpr Wired( CircuitChipNode node )
	{
		var global = compiler.FindGlobal( node.Text );
		if ( global is null || (global.Kind != CircuitChipGlobalKind.Input && global.Kind != CircuitChipGlobalKind.Output) )
			throw CircuitChipCompileError.At( node, $"->{node.Text} needs an input or output" );

		var name = global.Name;
		var input = global.Kind == CircuitChipGlobalKind.Input;
		return CircuitChipExpr.Of( CircuitChipType.Number, ( CircuitChipFrame f ) =>
		{
			f.Runtime.Spend( 1 );
			var chip = f.Runtime.Chip;
			return CircuitChipValues.Bool( input ? chip.WireInto( name ) is not null : CircuitChipSystem.IsOutputWired( chip, name ) );
		}, node );
	}
}
