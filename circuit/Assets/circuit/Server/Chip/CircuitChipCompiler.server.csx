//
// Host only. The Chip compiler's entry point.
//

/// <summary>
/// Compiles a Chip program (a <see cref="CircuitChipBundle"/>: source plus included files) into
/// a tree of closures, a <see cref="CircuitChipCompiled"/>. Steps: parse the main file and every
/// included file, declare the directive variables, hoist every function's signature (so calls
/// may come first and recurse), then compile the statements in order
/// (<see cref="CircuitChipStatements"/>, <see cref="CircuitChipExpressions"/>). Errors are
/// collected per statement, so one mistake doesn't hide the next. Player code can only call
/// what the library table (<see cref="CircuitChipLibrary"/>) offers.
/// </summary>
public sealed class CircuitChipCompiler
{
	/// <summary>
	/// The most diagnostics one compile reports.
	/// </summary>
	public const int MaxDiagnostics = 25;

	readonly Dictionary<string, string> includeSources;
	readonly Dictionary<string, CircuitChipProgram> includes = new( StringComparer.Ordinal );
	readonly HashSet<string> including = new( StringComparer.Ordinal );
	readonly Dictionary<string, CircuitChipGlobal> globals = new( StringComparer.Ordinal );
	readonly Dictionary<string, CircuitChipUserFunction> functions = new( StringComparer.Ordinal );
	readonly int maxIncludes;

	CircuitChipCompiler( CircuitChipBundle bundle, int maxIncludes )
	{
		includeSources = bundle?.Includes ?? new Dictionary<string, string>();
		this.maxIncludes = maxIncludes;
		Code = new CircuitChipCompiled();
	}

	/// <summary>
	/// What is being built.
	/// </summary>
	public CircuitChipCompiled Code { get; set; }

	/// <summary>
	/// The library functions player code may call.
	/// </summary>
	public CircuitChipFunctions Library => CircuitChipLibrary.Table();

	/// <summary>
	/// The body being compiled now.
	/// </summary>
	public CircuitChipBody Body { get; set; }

	/// <summary>
	/// How deep in blocks the current statement is within its body (0 = top level).
	/// </summary>
	public int Nesting { get; set; }

	/// <summary>
	/// Script calls only nest 128 deep, and running past that can't be caught, so the compiler
	/// bounds both its own nesting and the nesting of the code it makes. This is how many
	/// compile steps may nest (each takes up to four script calls).
	/// </summary>
	public const int MaxCompileDepth = 22;

	/// <summary>
	/// The most script calls the compiled code of one body may nest (statements count three,
	/// expressions one).
	/// </summary>
	public const int MaxFrames = 80;

	/// <summary>
	/// How many compile steps are nested now.
	/// </summary>
	public int CompileDepth { get; set; }

	/// <summary>
	/// How many script calls the compiled code nests at this point of the current body.
	/// </summary>
	public int Frames { get; set; }

	/// <summary>
	/// Starts compiling <paramref name="node"/>, whose code adds <paramref name="frames"/> nested
	/// calls. Fails when that nests too deeply.
	/// </summary>
	public void Enter( CircuitChipNode node, int frames )
	{
		if ( CompileDepth + 1 > MaxCompileDepth || Frames + frames > MaxFrames ) throw CircuitChipCompileError.At( node, CircuitChipParser.TooDeep );

		CompileDepth++;
		Frames += frames;
		if ( Body is not null && Frames > Body.MaxFrames ) Body.MaxFrames = Frames;
	}

	/// <summary>
	/// Finishes what <see cref="Enter"/> started.
	/// </summary>
	public void Leave( int frames )
	{
		CompileDepth--;
		Frames -= frames;
	}

	/// <summary>
	/// Compiles <paramref name="bundle"/>. Check <see cref="CircuitChipCompiled.Ok"/> and
	/// <see cref="CircuitChipCompiled.Diagnostics"/>.
	/// </summary>
	public static CircuitChipCompiled Compile( CircuitChipBundle bundle, int maxIncludes = 16 )
	{
		var compiler = new CircuitChipCompiler( bundle, maxIncludes );
		try
		{
			compiler.Run( bundle?.Source ?? "" );
		}
		catch ( Exception exception )
		{
			compiler.Code.Main = null;
			compiler.Report( CircuitChipDiagnostic.At( "", 0, 0, CircuitChipParser.Problem( exception ) ) );
		}

		return compiler.Code;
	}

	/// <summary>
	/// Compiles a bare source with no includes.
	/// </summary>
	public static CircuitChipCompiled Compile( string source ) => Compile( new CircuitChipBundle { Source = source ?? "" } );

	void Run( string source )
	{
		var program = CircuitChipParser.Parse( source, "", Code.Diagnostics );
		if ( program is null ) return;

		Code.Program = program;
		try
		{
			DeclareDirectives( program );
			Hoist( program );
		}
		catch ( CircuitChipCompileError error )
		{
			Report( error.Diagnostic );
			return;
		}

		if ( Code.Diagnostics.Count > 0 ) return;

		Body = new CircuitChipBody( CircuitChipType.Void, true );
		var main = new CircuitChipStatements( this ).Block( program.Root, false );
		Code.MainSlots = Body.Slots;
		Body = null;

		foreach ( var function in functions.Values )
		{
			if ( function.Body is null ) Report( CircuitChipDiagnostic.At( function.Node.File, function.Node.Line, function.Node.Column, $"Function {function.Key} was never compiled" ) );
		}

		Code.Globals = globals.Values.OrderBy( x => x.Slot ).ToList();
		Code.PortSpec = CircuitChipPortSpec.Format(
			program.Inputs.Select( x => new CircuitChipPort { Name = x.Name, Type = x.Port, IsInput = true } )
			.Concat( program.Outputs.Select( x => new CircuitChipPort { Name = x.Name, Type = x.Port, IsInput = false } ) ) );

		if ( Code.Diagnostics.Count == 0 ) Code.Main = main;
	}

	/// <summary>
	/// Records a problem (up to <see cref="MaxDiagnostics"/>).
	/// </summary>
	public void Report( CircuitChipDiagnostic diagnostic )
	{
		if ( diagnostic is not null && Code.Diagnostics.Count < MaxDiagnostics ) Code.Diagnostics.Add( diagnostic );
	}

	void DeclareDirectives( CircuitChipProgram program )
	{
		if ( program.Inputs.Count > CircuitChipPortSpec.MaxPorts || program.Outputs.Count > CircuitChipPortSpec.MaxPorts )
			throw CircuitChipCompileError.At( program.Root, $"A chip may have at most {CircuitChipPortSpec.MaxPorts} inputs and {CircuitChipPortSpec.MaxPorts} outputs" );

		foreach ( var input in program.Inputs ) DeclareGlobal( input.Name, input.Type, CircuitChipGlobalKind.Input, input.Port, input.Where );
		foreach ( var output in program.Outputs ) DeclareGlobal( output.Name, output.Type, CircuitChipGlobalKind.Output, output.Port, output.Where );
		foreach ( var persist in program.Persist ) DeclareGlobal( persist.Name, persist.Type, CircuitChipGlobalKind.Persist, CircuitType.Number, persist.Where );

		foreach ( var trigger in program.Triggers )
		{
			if ( !program.Inputs.Any( x => string.Equals( x.Name, trigger, StringComparison.OrdinalIgnoreCase ) ) )
				throw CircuitChipCompileError.At( program.Root, $"@trigger names '{trigger}', which isn't an input" );
		}
	}

	/// <summary>
	/// The global <paramref name="name"/>, or null.
	/// </summary>
	public CircuitChipGlobal FindGlobal( string name ) => globals.TryGetValue( name, out var global ) ? global : null;

	/// <summary>
	/// Declares a global variable. Fails when the name is taken.
	/// </summary>
	public CircuitChipGlobal DeclareGlobal( string name, CircuitChipType type, CircuitChipGlobalKind kind, CircuitType port, CircuitChipNode where )
	{
		if ( globals.TryGetValue( name, out var existing ) )
			throw CircuitChipCompileError.At( where, $"'{name}' is already declared (as {Describe( existing )})" );

		var global = new CircuitChipGlobal { Name = name, Slot = globals.Count, Type = type, Kind = kind, Port = port };
		globals[name] = global;
		return global;
	}

	/// <summary>
	/// "an input number", "a persist vector", … for messages.
	/// </summary>
	public static string Describe( CircuitChipGlobal global )
	{
		var kind = global.Kind == CircuitChipGlobalKind.Plain ? "" : global.Kind.ToString().ToLowerInvariant() + " ";
		return $"{(kind.Length > 0 && kind[0] == 'i' ? "an" : "a")} {kind}{CircuitChipTypes.Name( global.Type )}";
	}

	/// <summary>
	/// Allocates a $X slot for <paramref name="global"/>.
	/// </summary>
	public int DeltaSlot( CircuitChipGlobal global )
	{
		if ( global.DeltaSlot < 0 ) global.DeltaSlot = Code.DeltaCount++;
		return global.DeltaSlot;
	}

	/// <summary>
	/// Allocates a changed() call site.
	/// </summary>
	public int Site() => Code.SiteCount++;

	/// <summary>
	/// The user function <paramref name="name"/> taking <paramref name="types"/>, or null.
	/// </summary>
	/// <summary>
	/// The internal name of user method <paramref name="name"/> on <paramref name="receiver"/> ("v:sum").
	/// </summary>
	public static string MethodName( CircuitChipType receiver, string name ) => CircuitChipTypes.Code( receiver ) + ":" + name;

	/// <summary>
	/// The user function <paramref name="name"/> taking exactly <paramref name="types"/>, or null.
	/// </summary>
	public CircuitChipUserFunction FindFunction( string name, IEnumerable<CircuitChipType> types )
	{
		return functions.TryGetValue( CircuitChipUserFunction.KeyOf( name, types ), out var function ) ? function : null;
	}

	/// <summary>
	/// The user function declared by <paramref name="node"/> (hoisted earlier).
	/// </summary>
	public CircuitChipUserFunction FunctionFor( CircuitChipNode node )
	{
		return functions.Values.FirstOrDefault( x => x.Node == node );
	}

	/// <summary>
	/// The parsed include <paramref name="path"/>, parsing it on first use. Fails when it's missing,
	/// has directives, or there are too many includes.
	/// </summary>
	public CircuitChipProgram Include( string path, CircuitChipNode where )
	{
		if ( includes.TryGetValue( path, out var parsed ) ) return parsed;
		if ( !includeSources.TryGetValue( path, out var source ) ) throw CircuitChipCompileError.At( where, $"Can't find the included file '{path}'" );
		if ( includes.Count >= maxIncludes ) throw CircuitChipCompileError.At( where, $"A chip may include at most {maxIncludes} files" );

		var diagnostics = new List<CircuitChipDiagnostic>();
		var program = CircuitChipParser.Parse( source, path, diagnostics );
		if ( program is null ) throw new CircuitChipCompileError { Diagnostic = diagnostics[0] };

		if ( program.Name.Length > 0 || program.Inputs.Count > 0 || program.Outputs.Count > 0 || program.Persist.Count > 0 || !program.TriggerAll || program.Strict )
			throw CircuitChipCompileError.At( where, $"The included file '{path}' has directives; only the chip's own source may" );

		includes[path] = program;
		return program;
	}

	/// <summary>
	/// Marks <paramref name="path"/> as being compiled. Fails when it already is (an include cycle).
	/// </summary>
	public void EnterInclude( string path, CircuitChipNode where )
	{
		if ( !including.Add( path ) ) throw CircuitChipCompileError.At( where, $"'{path}' includes itself" );
	}

	/// <summary>
	/// Marks <paramref name="path"/> as done.
	/// </summary>
	public void LeaveInclude( string path ) => including.Remove( path );

	void Hoist( CircuitChipProgram program )
	{
		foreach ( var statement in program.Root.Children )
		{
			if ( statement is null ) continue;

			if ( statement.Kind == CircuitChipNodeKind.Function )
			{
				HoistFunction( statement );
				continue;
			}

			if ( statement.Kind != CircuitChipNodeKind.Include ) continue;
			if ( including.Contains( statement.Text ) ) continue;

			var include = Include( statement.Text, statement );
			if ( include.Root.Children.Count == 0 ) continue;

			including.Add( statement.Text );
			try
			{
				Hoist( include );
			}
			finally
			{
				including.Remove( statement.Text );
			}
		}
	}

	void HoistFunction( CircuitChipNode node )
	{
		if ( functions.Values.Any( x => x.Node == node ) ) return;

		var returns = CircuitChipTypes.Parse( node.TypeName );
		if ( returns is null ) throw CircuitChipCompileError.At( node, $"Unknown return type '{node.TypeName}'" );
		if ( CircuitChipLexer.IsKeyword( node.Text ) ) throw CircuitChipCompileError.At( node, $"'{node.Text}' is a reserved word" );

		var types = new List<CircuitChipType>();
		var names = new HashSet<string>( StringComparer.Ordinal );
		foreach ( var parameter in node.Params )
		{
			var type = CircuitChipTypes.Parse( parameter.TypeName );
			if ( type is null || type == CircuitChipType.Void ) throw CircuitChipCompileError.At( parameter, $"Unknown parameter type '{parameter.TypeName}'" );
			if ( !names.Add( parameter.Text ) ) throw CircuitChipCompileError.At( parameter, $"Parameter '{parameter.Text}' is declared twice" );
			types.Add( type.Value );
		}

		var name = node.Text;
		if ( !string.IsNullOrEmpty( node.TypeName2 ) )
		{
			var receiver = CircuitChipTypes.Parse( node.TypeName2 );
			if ( receiver is null || receiver == CircuitChipType.Void ) throw CircuitChipCompileError.At( node, $"Unknown method type '{node.TypeName2}'" );
			if ( names.Contains( "This" ) ) throw CircuitChipCompileError.At( node, "A method can't have a parameter called This" );

			var method = Library.Find( receiver.Value, node.Text, types );
			if ( method is not null && !method.Variadic ) throw CircuitChipCompileError.At( node, $"{node.TypeName2}:{node.Text}() is already a built-in method" );

			name = MethodName( receiver.Value, node.Text );
			types.Insert( 0, receiver.Value );
		}

		var function = new CircuitChipUserFunction { Name = name, Params = types.ToArray(), Returns = returns.Value, Node = node, IsMethod = name != node.Text };
		if ( functions.ContainsKey( function.Key ) ) throw CircuitChipCompileError.At( node, $"Function {function.Key} is declared twice" );
		var builtin = function.IsMethod ? null : Library.Find( CircuitChipType.Void, node.Text, types );
		if ( builtin is not null && !builtin.Variadic ) throw CircuitChipCompileError.At( node, $"Function {function.Key} is already a built-in function" );

		functions[function.Key] = function;
	}

	/// <summary>
	/// Compiles a function's body (its signature was hoisted).
	/// </summary>
	public void CompileFunction( CircuitChipNode node )
	{
		var function = FunctionFor( node );
		if ( function is null ) throw CircuitChipCompileError.At( node, "This function couldn't be declared" );

		var outer = Body;
		var outerNesting = Nesting;
		var outerFrames = Frames;
		Frames = 0;
		Body = new CircuitChipBody( function.Returns, false );
		Nesting = 0;
		try
		{
			var offset = function.IsMethod ? 1 : 0;
			if ( function.IsMethod ) Body.Declare( "This", function.Params[0] );
			for ( var i = 0; i < node.Params.Count; i++ ) Body.Declare( node.Params[i].Text, function.Params[i + offset] );
			function.Body = new CircuitChipStatements( this ).Block( node.Child( 0 ), false );
			function.Slots = Body.Slots;
			function.MaxFrames = Body.MaxFrames;
		}
		finally
		{
			Body = outer;
			Nesting = outerNesting;
			Frames = outerFrames;
		}
	}

	/// <summary>
	/// Compiles an event handler and adds it to the program.
	/// </summary>
	public void CompileEvent( CircuitChipNode node )
	{
		var expected = CircuitChipEvents.Params( node.Text );
		if ( expected is null ) throw CircuitChipCompileError.At( node, $"There is no event '{node.Text}' (events: tick, chat, input, removed)" );

		var types = new List<CircuitChipType>();
		foreach ( var parameter in node.Params )
		{
			var type = CircuitChipTypes.Parse( parameter.TypeName );
			if ( type is null || type == CircuitChipType.Void ) throw CircuitChipCompileError.At( parameter, $"Unknown parameter type '{parameter.TypeName}'" );
			types.Add( type.Value );
		}

		if ( !types.SequenceEqual( expected ) ) throw CircuitChipCompileError.At( node, $"Expected {CircuitChipEvents.Signature( node.Text )}" );

		var outer = Body;
		var outerNesting = Nesting;
		var outerFrames = Frames;
		Frames = 0;
		Body = new CircuitChipBody( CircuitChipType.Void, false );
		Nesting = 0;
		try
		{
			for ( var i = 0; i < node.Params.Count; i++ ) Body.Declare( node.Params[i].Text, types[i] );
			var handler = new CircuitChipHandler { Event = node.Text, Body = new CircuitChipStatements( this ).Block( node.Child( 0 ), false ), Slots = Body.Slots };

			if ( !Code.Events.TryGetValue( node.Text, out var list ) ) Code.Events[node.Text] = list = new List<CircuitChipHandler>();
			list.Add( handler );
		}
		finally
		{
			Body = outer;
			Nesting = outerNesting;
			Frames = outerFrames;
		}
	}
}
