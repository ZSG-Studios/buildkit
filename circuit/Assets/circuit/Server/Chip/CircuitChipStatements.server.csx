//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// Compiles Chip statements into closures that take a frame and return a
/// <see cref="CircuitChipFlow"/> code. Every statement costs one op and records its line (for
/// error messages); every loop round costs one more, so even an empty endless loop hits the quota.
/// </summary>
public sealed class CircuitChipStatements
{
	readonly CircuitChipCompiler compiler;

	/// <summary>
	/// The statement compiler of <paramref name="compiler"/>.
	/// </summary>
	public CircuitChipStatements( CircuitChipCompiler compiler )
	{
		this.compiler = compiler;
		Expressions = new CircuitChipExpressions( compiler );
	}

	CircuitChipExpressions Expressions { get; set; }

	CircuitChipBody Body => compiler.Body;

	/// <summary>
	/// Compiles a block. With <paramref name="scoped"/>, it gets its own scope for local variables.
	/// A statement that fails to compile is reported and skipped, so later ones are still checked.
	/// </summary>
	public System.Func<CircuitChipFrame, int> Block( CircuitChipNode block, bool scoped )
	{
		var compiled = new List<System.Func<CircuitChipFrame, int>>();
		if ( block is null ) return ( CircuitChipFrame f ) => CircuitChipFlow.Next;

		if ( scoped )
		{
			Body.Push();
			compiler.Nesting++;
		}

		try
		{
			foreach ( var statement in block.Children )
			{
				if ( statement is null ) continue;

				try
				{
					var run = Statement( statement );
					if ( run is not null ) compiled.Add( run );
				}
				catch ( CircuitChipCompileError error )
				{
					compiler.Report( error.Diagnostic );
				}
				catch ( Exception exception )
				{
					compiler.Report( CircuitChipDiagnostic.At( statement.File ?? "", statement.Line, statement.Column, CircuitChipParser.Problem( exception ) ) );
				}
			}
		}
		finally
		{
			if ( scoped )
			{
				Body.Pop();
				compiler.Nesting--;
			}
		}

		var list = compiled.ToArray();
		if ( list.Length == 1 ) return list[0];

		return ( CircuitChipFrame f ) =>
		{
			for ( var i = 0; i < list.Length; i++ )
			{
				var flow = list[i]( f );
				if ( flow != CircuitChipFlow.Next ) return flow;
			}

			return CircuitChipFlow.Next;
		};
	}

	System.Func<CircuitChipFrame, int> Statement( CircuitChipNode node )
	{
		compiler.Enter( node, 3 );
		try
		{
			return CompileStatement( node );
		}
		finally
		{
			compiler.Leave( 3 );
		}
	}

	System.Func<CircuitChipFrame, int> CompileStatement( CircuitChipNode node )
	{
		System.Func<CircuitChipFrame, int> run;

		switch ( node.Kind )
		{
			case CircuitChipNodeKind.Block: return Block( node, false );
			case CircuitChipNodeKind.Function:
				if ( !Body.IsMain || compiler.Nesting > 0 ) throw CircuitChipCompileError.At( node, "Functions can only be declared at the top level" );
				compiler.CompileFunction( node );
				return null;
			case CircuitChipNodeKind.Event:
				if ( !Body.IsMain || compiler.Nesting > 0 ) throw CircuitChipCompileError.At( node, "Events can only be declared at the top level" );
				compiler.CompileEvent( node );
				return null;
			case CircuitChipNodeKind.Include: return Include( node );
			case CircuitChipNodeKind.If: run = If( node ); break;
			case CircuitChipNodeKind.While: run = While( node ); break;
			case CircuitChipNodeKind.DoWhile: run = DoWhile( node ); break;
			case CircuitChipNodeKind.For: run = For( node ); break;
			case CircuitChipNodeKind.Foreach: run = Foreach( node ); break;
			case CircuitChipNodeKind.Switch: run = Switch( node ); break;
			case CircuitChipNodeKind.Break:
				if ( Body.Breakable == 0 ) throw CircuitChipCompileError.At( node, "'break' is only allowed in a loop or switch" );
				return Transfer( node, CircuitChipFlow.Break );
			case CircuitChipNodeKind.Continue:
				if ( Body.Loops == 0 ) throw CircuitChipCompileError.At( node, "'continue' is only allowed in a loop" );
				return Transfer( node, CircuitChipFlow.Continue );
			case CircuitChipNodeKind.Return: run = Return( node ); break;
			case CircuitChipNodeKind.Expression: run = ExpressionStatement( node ); break;
			case CircuitChipNodeKind.Assign: run = Assign( node ); break;
			case CircuitChipNodeKind.Local: run = Local( node ); break;
			case CircuitChipNodeKind.IndexAssign: run = IndexAssign( node ); break;
			case CircuitChipNodeKind.Increment: return Increment( node );
			default: throw CircuitChipCompileError.At( node, "This isn't a statement" );
		}

		var line = node.Line;
		var file = node.File;
		return ( CircuitChipFrame f ) =>
		{
			var runtime = f.Runtime;
			runtime.Line = line;
			runtime.File = file;
			runtime.Spend( 1 );
			return run( f );
		};
	}

	// The transfer itself is constant. Charge at its source location without a second delegate.
	static System.Func<CircuitChipFrame, int> Transfer( CircuitChipNode node, int flow )
	{
		var line = node.Line;
		var file = node.File;
		return ( CircuitChipFrame f ) =>
		{
			var runtime = f.Runtime;
			runtime.Line = line;
			runtime.File = file;
			runtime.Spend( 1 );
			return flow;
		};
	}

	System.Func<CircuitChipFrame, int> Include( CircuitChipNode node )
	{
		if ( !Body.IsMain || compiler.Nesting > 0 ) throw CircuitChipCompileError.At( node, "#include can only be used at the top level" );

		var program = compiler.Include( node.Text, node );
		compiler.EnterInclude( node.Text, node );
		try
		{
			return Block( program.Root, false );
		}
		finally
		{
			compiler.LeaveInclude( node.Text );
		}
	}

	System.Func<CircuitChipFrame, object> Condition( CircuitChipNode node ) => Expressions.Value( node ).Run;

	System.Func<CircuitChipFrame, int> If( CircuitChipNode node )
	{
		var conditions = new List<System.Func<CircuitChipFrame, object>>();
		var blocks = new List<System.Func<CircuitChipFrame, int>>();
		var count = node.Children.Count;

		for ( var i = 0; i + 1 < count; i += 2 )
		{
			conditions.Add( Condition( node.Children[i] ) );
			blocks.Add( Block( node.Children[i + 1], true ) );
		}

		var otherwise = count % 2 == 1 ? Block( node.Children[count - 1], true ) : null;
		var tests = conditions.ToArray();
		var bodies = blocks.ToArray();

		return ( CircuitChipFrame f ) =>
		{
			for ( var i = 0; i < tests.Length; i++ )
			{
				if ( CircuitChipValues.IsTrue( tests[i]( f ) ) ) return bodies[i]( f );
			}

			return otherwise is null ? CircuitChipFlow.Next : otherwise( f );
		};
	}

	System.Func<CircuitChipFrame, int> Loop( CircuitChipNode block )
	{
		Body.Loops++;
		Body.Breakable++;
		try
		{
			return Block( block, true );
		}
		finally
		{
			Body.Loops--;
			Body.Breakable--;
		}
	}

	System.Func<CircuitChipFrame, int> While( CircuitChipNode node )
	{
		var condition = Condition( node.Child( 0 ) );
		var body = Loop( node.Child( 1 ) );

		return ( CircuitChipFrame f ) =>
		{
			while ( CircuitChipValues.IsTrue( condition( f ) ) )
			{
				f.Runtime.Spend( 1 );
				var flow = body( f );
				if ( flow == CircuitChipFlow.Break ) break;
				if ( flow == CircuitChipFlow.Return ) return flow;
			}

			return CircuitChipFlow.Next;
		};
	}

	System.Func<CircuitChipFrame, int> DoWhile( CircuitChipNode node )
	{
		var body = Loop( node.Child( 0 ) );
		var condition = Condition( node.Child( 1 ) );

		return ( CircuitChipFrame f ) =>
		{
			do
			{
				f.Runtime.Spend( 1 );
				var flow = body( f );
				if ( flow == CircuitChipFlow.Break ) break;
				if ( flow == CircuitChipFlow.Return ) return flow;
			}
			while ( CircuitChipValues.IsTrue( condition( f ) ) );

			return CircuitChipFlow.Next;
		};
	}

	// A numeric index lives only in its loop body. Its frame slot is object-typed, so
	// storing a double there boxes it even when no statement can observe the index.
	// Treat any mention (including shadowing) as a use. Bound the extra compiler work
	// and keep the normal store for larger bodies or indirect source.
	static bool NeedsIndex( CircuitChipNode block, string name )
	{
		var pending = new Stack<CircuitChipNode>();
		pending.Push( block );
		var remaining = 64;
		while ( pending.Count > 0 )
		{
			var item = pending.Pop();
			if ( item is null ) continue;
			if ( item.Text == name || item.Text2 == name || item.Params.Count > 0 || item.Kind == CircuitChipNodeKind.Include ) return true;
			if ( item.Children.Count > remaining ) return true;
			remaining -= item.Children.Count;
			foreach ( var child in item.Children ) pending.Push( child );
		}

		return false;
	}

	System.Func<CircuitChipFrame, int> For( CircuitChipNode node )
	{
		var start = Expressions.Typed( node.Child( 0 ), CircuitChipType.Number, "The start of a for loop" ).Run;
		var end = Expressions.Typed( node.Child( 1 ), CircuitChipType.Number, "The end of a for loop" ).Run;
		var step = node.Child( 2 ) is null ? null : Expressions.Typed( node.Child( 2 ), CircuitChipType.Number, "The step of a for loop" ).Run;

		Body.Push();
		compiler.Nesting++;
		try
		{
			var slot = Body.Declare( node.Text, CircuitChipType.Number ).Slot;
			var body = Loop( node.Child( 3 ) );
			var needsIndex = NeedsIndex( node.Child( 3 ), node.Text );

			// Loop already compiled the body, including type, scope and write checks.
			// An independent counter update cannot break, return or read the index.
			var block = node.Child( 3 );
			var update = block is not null && block.Children.Count == 1 ? block.Child( 0 ) : null;
			var updateSlot = -1;
			var localUpdate = false;
			var updateLine = 0;
			var updateFile = "";
			var change = 0.0;
			if ( !needsIndex && update is not null && update.Kind == CircuitChipNodeKind.Increment && compiler.Code.Diagnostics.Count == 0 )
			{
				var local = Body.Find( update.Text );
				localUpdate = local is not null;
				updateSlot = localUpdate ? local.Slot : compiler.FindGlobal( update.Text ).Slot;
				updateLine = update.Line;
				updateFile = update.File;
				change = update.Op == "++" ? 1.0 : -1.0;
			}

			return ( CircuitChipFrame f ) =>
			{
				var from = (double)start( f );
				var to = (double)end( f );
				var by = step is null ? 1.0 : (double)step( f );
				if ( by == 0 || !double.IsFinite( by ) || !double.IsFinite( from ) || !double.IsFinite( to ) ) return CircuitChipFlow.Next;

				// The frame owns the same runtime and local array for the entire call.
				var runtime = f.Runtime;
				var locals = f.Locals;
				var ascending = by > 0;
				if ( updateSlot >= 0 )
				{
					// The first loop charge still sees the for location. This single
					// update runs no other statements, so its location then stays current.
					// Select the frame's storage once. Read the slot only after both charges.
					var values = localUpdate ? locals : runtime.Globals;
					var index = from;
					while ( ascending ? index <= to : index >= to )
					{
						runtime.Spend( 1 );
						runtime.Line = updateLine;
						runtime.File = updateFile;
						runtime.Spend( 1 );
						var value = (double)values[updateSlot] + change;
						index += by;

						// No index reads, calls or other statements in this body. Keep each
						// floating-point addition and comparison, including non-advancing steps.
						// Publish the slot before any charge that could observe or halt it.
						var pairs = runtime.Quota.UncheckedPairs( runtime.Policy );
						var done = 0;
						while ( done < pairs && (ascending ? index <= to : index >= to) )
						{
							value += change;
							index += by;
							done++;
						}
						if ( done > 0 ) runtime.Spend( 2 * done );
						values[updateSlot] = value;
					}
					return CircuitChipFlow.Next;
				}

				for ( var i = from; ascending ? i <= to : i >= to; i += by )
				{
					runtime.Spend( 1 );
					if ( needsIndex ) locals[slot] = i;
					var flow = body( f );
					if ( flow == CircuitChipFlow.Break ) break;
					if ( flow == CircuitChipFlow.Return ) return flow;
				}

				return CircuitChipFlow.Next;
			};
		}
		finally
		{
			Body.Pop();
			compiler.Nesting--;
		}
	}

	System.Func<CircuitChipFrame, int> Foreach( CircuitChipNode node )
	{
		var collection = Expressions.Value( node.Child( 0 ) );
		var isArray = collection.Type == CircuitChipType.Array;
		if ( !isArray && collection.Type != CircuitChipType.Table ) throw CircuitChipCompileError.At( node, $"foreach needs an array or table, not a {CircuitChipTypes.Name( collection.Type )}" );

		var keyType = isArray ? CircuitChipType.Number : CircuitChipType.String;
		if ( node.TypeName.Length > 0 && CircuitChipTypes.Parse( node.TypeName ) != keyType )
			throw CircuitChipCompileError.At( node, $"The key of a{(isArray ? "n array" : " table")} is a {CircuitChipTypes.Name( keyType )}" );

		var valueType = CircuitChipTypes.Parse( node.TypeName2 );
		if ( valueType is null || valueType == CircuitChipType.Void ) throw CircuitChipCompileError.At( node, $"Unknown type '{node.TypeName2}'" );
		var type = valueType.Value;

		var source = collection.Run;
		Body.Push();
		compiler.Nesting++;
		try
		{
			var keySlot = Body.Declare( node.Text, keyType ).Slot;
			var valueSlot = Body.Declare( node.Text2, type ).Slot;
			var body = Loop( node.Child( 1 ) );

			if ( isArray )
			{
				return ( CircuitChipFrame f ) =>
				{
					var items = ((CircuitChipArray)source( f )).Items.ToArray();
					for ( var i = 0; i < items.Length; i++ )
					{
						f.Runtime.Spend( 1 );
						if ( CircuitChipValues.TypeOf( items[i] ) != type ) continue;

						f.Locals[keySlot] = (double)(i + 1);
						f.Locals[valueSlot] = items[i];
						var flow = body( f );
						if ( flow == CircuitChipFlow.Break ) break;
						if ( flow == CircuitChipFlow.Return ) return flow;
					}

					return CircuitChipFlow.Next;
				};
			}

			return ( CircuitChipFrame f ) =>
			{
				var table = (CircuitChipTable)source( f );
				foreach ( var key in table.Keys.ToArray() )
				{
					f.Runtime.Spend( 1 );
					if ( !table.Fields.TryGetValue( key, out var value ) || CircuitChipValues.TypeOf( value ) != type ) continue;

					f.Locals[keySlot] = key;
					f.Locals[valueSlot] = value;
					var flow = body( f );
					if ( flow == CircuitChipFlow.Break ) break;
					if ( flow == CircuitChipFlow.Return ) return flow;
				}

				return CircuitChipFlow.Next;
			};
		}
		finally
		{
			Body.Pop();
			compiler.Nesting--;
		}
	}

	System.Func<CircuitChipFrame, int> Switch( CircuitChipNode node )
	{
		var subject = Expressions.Value( node.Child( 0 ) );
		var values = new List<System.Func<CircuitChipFrame, object>>();
		var blocks = new List<System.Func<CircuitChipFrame, int>>();
		var defaultIndex = -1;

		Body.Breakable++;
		try
		{
			for ( var i = 1; i < node.Children.Count; i++ )
			{
				var item = node.Children[i];
				if ( item.Kind == CircuitChipNodeKind.Default )
				{
					defaultIndex = values.Count;
					values.Add( null );
					blocks.Add( Block( item.Child( 0 ), true ) );
					continue;
				}

				var value = Expressions.Value( item.Child( 0 ) );
				if ( value.Type != subject.Type ) throw CircuitChipCompileError.At( item, $"This case is a {CircuitChipTypes.Name( value.Type )}, but the switch is on a {CircuitChipTypes.Name( subject.Type )}" );

				values.Add( value.Run );
				blocks.Add( Block( item.Child( 1 ), true ) );
			}
		}
		finally
		{
			Body.Breakable--;
		}

		var tests = values.ToArray();
		var bodies = blocks.ToArray();
		var on = subject.Run;

		return ( CircuitChipFrame f ) =>
		{
			var value = on( f );
			var start = defaultIndex;
			for ( var i = 0; i < tests.Length; i++ )
			{
				if ( tests[i] is null ) continue;

				f.Runtime.Spend( 1 );
				if ( CircuitChipValues.Same( value, tests[i]( f ) ) )
				{
					start = i;
					break;
				}
			}

			if ( start < 0 ) return CircuitChipFlow.Next;

			for ( var i = start; i < bodies.Length; i++ )
			{
				var flow = bodies[i]( f );
				if ( flow == CircuitChipFlow.Break ) return CircuitChipFlow.Next;
				if ( flow != CircuitChipFlow.Next ) return flow;
			}

			return CircuitChipFlow.Next;
		};
	}

	System.Func<CircuitChipFrame, int> Return( CircuitChipNode node )
	{
		var returns = Body.Returns;
		var valueNode = node.Child( 0 );

		if ( returns == CircuitChipType.Void )
		{
			if ( valueNode is not null ) throw CircuitChipCompileError.At( node, Body.IsMain ? "The main program can't return a value" : "This function returns nothing (void)" );
			return ( CircuitChipFrame f ) => CircuitChipFlow.Return;
		}

		if ( valueNode is null ) throw CircuitChipCompileError.At( node, $"This function must return a {CircuitChipTypes.Name( returns )}" );

		var value = Expressions.Typed( valueNode, returns, "The returned value" ).Run;
		return ( CircuitChipFrame f ) =>
		{
			f.Returned = value( f );
			return CircuitChipFlow.Return;
		};
	}

	System.Func<CircuitChipFrame, int> ExpressionStatement( CircuitChipNode node )
	{
		var run = Expressions.Compile( node.Child( 0 ) ).Run;
		return ( CircuitChipFrame f ) =>
		{
			run( f );
			return CircuitChipFlow.Next;
		};
	}

	System.Func<CircuitChipFrame, int> Local( CircuitChipNode node )
	{
		if ( Body.DeclaredHere( node.Text ) ) throw CircuitChipCompileError.At( node, $"'{node.Text}' is already declared in this block" );

		var value = Expressions.Value( node.Child( 0 ) );
		var slot = Body.Declare( node.Text, value.Type ).Slot;
		var run = value.Run;
		return ( CircuitChipFrame f ) =>
		{
			f.Locals[slot] = run( f );
			return CircuitChipFlow.Next;
		};
	}

	System.Func<CircuitChipFrame, int> Assign( CircuitChipNode node )
	{
		var value = Expressions.Value( node.Child( 0 ) );
		if ( node.Op != "=" )
		{
			var current = Expressions.Read( node.Text, node );
			value = CircuitChipOperators.Binary( node.Op.Substring( 0, node.Op.Length - 1 ), current, value, node );
		}

		var write = Expressions.Write( node.Text, value.Type, node );
		var run = value.Run;
		return ( CircuitChipFrame f ) =>
		{
			write( f, run( f ) );
			return CircuitChipFlow.Next;
		};
	}

	System.Func<CircuitChipFrame, int> Increment( CircuitChipNode node )
	{
		var current = Expressions.Read( node.Text, node );
		if ( current.Type != CircuitChipType.Number ) throw CircuitChipCompileError.At( node, $"'{node.Op}' needs a number, and {node.Text} is a {CircuitChipTypes.Name( current.Type )}" );

		// Keep the normal assignment checks (including read-only inputs). Read and Write
		// both resolve the innermost local first, otherwise the same existing global.
		Expressions.Write( node.Text, CircuitChipType.Number, node );
		// Fuse the statement prologue with the update. Spend must precede even the slot read.
		var line = node.Line;
		var file = node.File;
		var local = Body.Find( node.Text );
		var by = node.Op == "++" ? 1.0 : -1.0;
		if ( local is not null )
		{
			var slot = local.Slot;
			return ( CircuitChipFrame f ) =>
			{
				var runtime = f.Runtime;
				runtime.Line = line;
				runtime.File = file;
				runtime.Spend( 1 );
				var values = f.Locals;
				values[slot] = (double)values[slot] + by;
				return CircuitChipFlow.Next;
			};
		}

		var globalSlot = compiler.FindGlobal( node.Text ).Slot;
		return ( CircuitChipFrame f ) =>
		{
			var runtime = f.Runtime;
			runtime.Line = line;
			runtime.File = file;
			runtime.Spend( 1 );
			var values = runtime.Globals;
			values[globalSlot] = (double)values[globalSlot] + by;
			return CircuitChipFlow.Next;
		};
	}

	System.Func<CircuitChipFrame, int> IndexAssign( CircuitChipNode node )
	{
		var collection = Expressions.Value( node.Child( 0 ) );
		var index = Expressions.Value( node.Child( 1 ) );
		var value = Expressions.Value( node.Child( 2 ) );
		var type = Expressions.IndexType( node, value.Type );
		if ( value.Type != type ) throw CircuitChipCompileError.At( node, $"Can't store a {CircuitChipTypes.Name( value.Type )} as a {CircuitChipTypes.Name( type )}" );

		var target = collection.Run;
		var at = index.Run;
		var run = value.Run;

		if ( collection.Type == CircuitChipType.Array )
		{
			if ( index.Type != CircuitChipType.Number ) throw CircuitChipCompileError.At( node, "An array index must be a number" );
			if ( type == CircuitChipType.Array || type == CircuitChipType.Table ) throw CircuitChipCompileError.At( node, "Arrays can't hold arrays or tables (use a table)" );

			return ( CircuitChipFrame f ) =>
			{
				var array = (CircuitChipArray)target( f );
				CircuitChipArrayLib.Store( f.Runtime, array, (double)at( f ), run( f ) );
				return CircuitChipFlow.Next;
			};
		}

		if ( collection.Type != CircuitChipType.Table ) throw CircuitChipCompileError.At( node, $"Can't index a {CircuitChipTypes.Name( collection.Type )}" );
		if ( index.Type != CircuitChipType.String && index.Type != CircuitChipType.Number ) throw CircuitChipCompileError.At( node, "A table key must be a string or a number" );

		return ( CircuitChipFrame f ) =>
		{
			var table = (CircuitChipTable)target( f );
			table.Set( CircuitChipValues.Text( at( f ) ), run( f ), f.Runtime.Policy.MaxCollectionItems );
			return CircuitChipFlow.Next;
		};
	}
}
