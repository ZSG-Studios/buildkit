// Compiles a game's code, normally Sandbox's (code whitelist on), and then the addons' scripts with a copy of an engine's
// own compilers, and asks its script resolver for type names. Nothing is played. Run by tools/Check-Steam.ps1.
// Usage: <engine folder> <Code folder> <names file> <client|server> <Assets folder>...
// A client compiles the game code without SERVER and never gets .server.csx scripts.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Sandbox;
using Sandbox.Engine;
using Sandbox.Internal;

var game = Path.GetFullPath( args[0] );
var managed = Path.Combine( game, "bin", "managed" );
AssemblyLoadContext.Default.Resolving += ( context, name ) =>
{
	var path = Path.Combine( managed, name.Name + ".dll" );
	return File.Exists( path ) ? context.LoadFromAssemblyPath( path ) : null;
};
return await Check.Run( game, managed, args[1], args[2], args[3] == "server", args.Skip( 4 ).ToArray() );

static class Check
{
	public static async Task<int> Run( string game, string managed, string code, string names, bool server, string[] roots )
	{
		Environment.CurrentDirectory = game;
		NetCore.InitializeInterop( game );
		Api.Init();
		Application.IsUnitTest = true;

		using var group = new CompileGroup( "steam-check" );
		group.ReferenceProvider = new References( managed );
		group.PrintErrorsInConsole = false;
		var settings = new Compiler.Configuration();
		if ( !settings.Whitelist ) { Console.WriteLine( "FAIL whitelist is not on by default" ); return 1; }
		settings.IgnoreFolders.Add( "editor" );
		settings.IgnoreFolders.Add( "unittest" );
		settings.DefineConstants = server ? "SANDBOX;SERVER" : "SANDBOX";
		var compiler = group.CreateCompiler( "local.sandbox", code, settings );
		compiler.GeneratedCode.AppendLine( "global using static Sandbox.Internal.GlobalGameNamespace;" );
		compiler.GeneratedCode.AppendLine( "global using Microsoft.AspNetCore.Components;" );
		compiler.GeneratedCode.AppendLine( "global using Microsoft.AspNetCore.Components.Rendering;" );
		var built = await group.BuildAsync();
		if ( !built )
		{
			foreach ( var d in group.BuildResult.Diagnostics.Where( x => x.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error ) ) Console.WriteLine( d );
			Console.WriteLine( "FAIL game code" );
			return 1;
		}
		Console.WriteLine( "PASS game code, whitelist on" );
		var gameCode = Assembly.Load( compiler.Output.AssemblyData );

		var library = new TypeLibrary();
		library.AddIntrinsicTypes();
		library.AddAssembly( typeof( TypeLibrary ).Assembly, false );
		library.AddAssembly( typeof( Vector3 ).Assembly, false );
		library.AddAssembly( typeof( Scene ).Assembly, false );
		library.AddAssembly( gameCode, true );
		GlobalContext.Current = GlobalContext.Game = new GlobalContext { TypeLibrary = library, UISystem = new UISystem(), ReplaceScriptAssembly = ( old, next ) => null };
		GlobalToolsNamespace.EditorTypeLibrary = new TypeLibrary();
		GlobalToolsNamespace.EditorTypeLibrary.AddIntrinsicTypes();

		var files = new Dictionary<string, string>( StringComparer.Ordinal );
		foreach ( var assets in roots )
			foreach ( var file in Directory.GetFiles( assets, "*", SearchOption.AllDirectories ) )
			{
				var key = Path.GetRelativePath( assets, file ).Replace( '\\', '/' ).ToLowerInvariant();
				// A part is script text the turret and Sign run only when Circuit is there.
				var part = key.EndsWith( ".txt" ) && (key.StartsWith( "turret/circuit/" ) || key.StartsWith( "sign/circuit/" ));
				if ( !key.EndsWith( ".csx" ) && !part ) continue;
				if ( !server && key.EndsWith( ".server.csx" ) ) continue;
				// Two folders may hold the same relative path.
				if ( files.ContainsKey( part ? key + ".csx" : key ) ) key = $"{Path.GetFileName( assets ).ToLowerInvariant()}/{key}";
				files[part ? key + ".csx" : key] = File.ReadAllText( file );
			}

		var result = Game.Scripting.LoadFiles( files );
		foreach ( var e in result.Diagnostics ) Console.WriteLine( $"{e.ResourcePath}({e.Line},{e.Column}): {e.Message}" );
		var scripts = result.Success && result.Diagnostics.Count == 0;
		Console.WriteLine( $"{(scripts ? "PASS" : "FAIL")} {files.Count} scripts, {result.Diagnostics.Count} diagnostics" );

		var types = TypeNames( names );
		await Members( group, compiler, gameCode, files, Path.Combine( code, "..", "..", "typed" ) );
		// A client's scripts name host types that are not there.
		var members = !server || ScriptMembers.Check( files, compiler.Output.AssemblyData, managed, Usings( gameCode ) );
		return types && scripts && members ? 0 : 1;
	}


	// The script engine binds members when a line first runs, so the same files also go through the C# compiler,
	// which finds a member this engine does not have.
	static async Task Members( CompileGroup group, Compiler compiler, Assembly gameCode, Dictionary<string, string> files, string typed )
	{
		// The other realm's pass leaves its files here.
		if ( Directory.Exists( typed ) ) Directory.Delete( typed, true );
		Directory.CreateDirectory( typed );
		var n = 0;
		foreach ( var (key, text) in files )
		{
			var root = (CompilationUnitSyntax)CSharpSyntaxTree.ParseText( text ).GetRoot();
			var top = root.Members.OfType<GlobalStatementSyntax>().ToArray();
			var body = text;
			if ( top.Length > 0 )
			{
				var usings = string.Concat( root.Usings.Select( x => x.ToFullString() ) );
				var rest = string.Concat( root.Members.Where( x => x is not GlobalStatementSyntax ).Select( x => x.ToFullString() ) );
				var run = string.Concat( top.Select( x => x.ToFullString() ) );
				body = $"{usings}\n{rest}\nstatic class TopLevel{n} {{ static async System.Threading.Tasks.Task<object> Run() {{ {run}\n#pragma warning disable\nreturn null; }} }}";
			}
			File.WriteAllText( Path.Combine( typed, key.Replace( '/', '~' ) + ".cs" ), body );
			n++;
		}
		var plain = group.CreateCompiler( "local.scripts", typed, new Compiler.Configuration { Whitelist = false } );
		plain.AddReference( compiler );
		plain.GeneratedCode.AppendLine( Usings( gameCode ) );
		await group.BuildAsync();
		foreach ( var d in group.BuildResult.Diagnostics.Where( x => x.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error ) )
			Console.WriteLine( $"C#: {Path.GetFileNameWithoutExtension( d.Location.GetLineSpan().Path ).Replace( '~', '/' )} {d.Id} {d.GetMessage()}" );
	}

	// What every script may name without a using.
	static string Usings( Assembly gameCode )
	{
		var spaces = gameCode.GetTypes().Select( x => x.Namespace ).Where( x => x is not null && !x.StartsWith( "Microsoft" ) && !x.Contains( '<' ) );
		return "global using static Sandbox.Internal.GlobalGameNamespace;\n" + string.Concat( spaces.Concat( new[] { "System", "System.Collections.Generic", "System.Linq", "System.Threading.Tasks", "Sandbox" } ).Distinct().Select( x => $"global using {x};\n" ) );
	}

	// The same question tools/ScriptTypes.ps1 asks a running editor: does the script resolver know the name?
	static bool TypeNames( string names )
	{
		var engine = new HashSet<string>();
		var assemblies = new[] { "Sandbox.Engine", "Sandbox.System", "Sandbox.UI", "Sandbox.Filesystem", "Sandbox.Reflection" };
		foreach ( var assembly in AppDomain.CurrentDomain.GetAssemblies() )
		{
			if ( !assemblies.Contains( assembly.GetName().Name ) ) continue;
			foreach ( var type in assembly.GetExportedTypes() )
				if ( !type.IsNested && !type.IsGenericType && !type.IsSubclassOf( typeof( Attribute ) ) ) engine.Add( type.Name );
		}

		static string Refusal( string name )
		{
			var script = Game.Scripting.CreateScript( "System.Collections.Generic.List<" + name + "> a = null; return \"ok\";" );
			string answer = null;
			try { answer = script.RunAndReturn<string>(); }
			catch ( Exception e ) { return e.Message; }
			return answer == "ok" ? null : script.LastError?.Message ?? "no answer";
		}
		static bool Resolves( string name ) => Refusal( name ) is not { } why || why.Contains( "is ambiguous" ) || why.Contains( "cannot be used as a value type" );

		// Controls: a check that cannot tell these apart proves nothing.
		foreach ( var usable in new[] { "Button", "Vector3", "Networking" } )
			if ( !Resolves( usable ) ) { Console.WriteLine( $"FAIL type names: blind, refused {usable}: {Refusal( usable )}" ); return false; }
		foreach ( var unusable in new[] { "InputFocus", "Clipboard", "NoSuchTypeHere" } )
			if ( Resolves( unusable ) ) { Console.WriteLine( $"FAIL type names: blind, accepted {unusable}" ); return false; }

		var used = File.ReadAllLines( names );
		var checkedNames = used.Where( engine.Contains ).ToArray();
		var refused = checkedNames.Where( x => !Resolves( x ) ).OrderBy( x => x ).ToArray();
		foreach ( var name in refused ) Console.WriteLine( $"refused type name: {name} ({Refusal( name )})" );
		Console.WriteLine( $"{(refused.Length == 0 ? "PASS" : "FAIL")} type names: {checkedNames.Length} checked, {refused.Length} refused" );
		return refused.Length == 0;
	}

	sealed class References( string managed ) : ICompileReferenceProvider
	{
		readonly Dictionary<string, string> paths = Directory.GetFiles( managed, "*.dll", SearchOption.AllDirectories )
			.GroupBy( Path.GetFileNameWithoutExtension, StringComparer.OrdinalIgnoreCase )
			.ToDictionary( x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase );
		public Microsoft.CodeAnalysis.PortableExecutableReference Lookup( string reference )
			=> paths.TryGetValue( reference, out var path ) ? Microsoft.CodeAnalysis.MetadataReference.CreateFromFile( path ) : null;
	}
}
