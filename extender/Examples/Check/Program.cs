// Checks the example addons without an editor: their members against the Extender with the C# compiler, then the
// scripts themselves with the engine's script compiler, then Smoke.csx. The assembly is named like an engine
// test so it may set up the engine.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Reflection;
using System.Runtime.Loader;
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
return await Check.Run( game, managed, args[1], args[2], args.Skip( 3 ).ToArray() );

static class Check
{
	public static async Task<int> Run( string game, string managed, string code, string smoke, string[] addons )
	{
		Environment.CurrentDirectory = game;
		NetCore.InitializeInterop( game );
		Api.Init();
		Application.IsUnitTest = true;

		using var group = new CompileGroup( "extender-check" );
		group.ReferenceProvider = new References( managed );
		group.PrintErrorsInConsole = false;
		var settings = new Compiler.Configuration();
		settings.IgnoreFolders.Add( "editor" );
		settings.IgnoreFolders.Add( "unittest" );
		var compiler = group.CreateCompiler( "local.sandbox_extender", code, settings );
		compiler.GeneratedCode.AppendLine( "global using static Sandbox.Internal.GlobalGameNamespace;" );
		compiler.GeneratedCode.AppendLine( "global using Microsoft.AspNetCore.Components;" );
		compiler.GeneratedCode.AppendLine( "global using Microsoft.AspNetCore.Components.Rendering;" );
		if ( !await group.BuildAsync() ) { Console.WriteLine( "FAIL extender code" ); return 1; }
		var typed = Path.Combine( Path.GetTempPath(), "buildkit-examples-typed" );
		if ( Directory.Exists( typed ) ) Directory.Delete( typed, true );
		Directory.CreateDirectory( typed );
		var n = 0;
		foreach ( var addon in addons )
			foreach ( var file in Directory.GetFiles( Path.Combine( addon, "Assets" ), "*.csx", SearchOption.AllDirectories ) )
			{
				var text = File.ReadAllText( file );
				// Startup files hold top-level statements, which plain C# wants inside a method.
				if ( file.EndsWith( "Startup.server.csx" ) )
				{
					var lines = text.Split( (char)10 );
					var usings = string.Join( (char)10, lines.Where( x => x.StartsWith( "using " ) ) );
					var rest = string.Join( (char)10, lines.Where( x => !x.StartsWith( "using " ) ) );
					File.WriteAllText( Path.Combine( typed, $"{n++}.cs" ), usings + $" static class Startup{n} {{ static void Run() {{ " + rest + " } }" );
					continue;
				}
				File.Copy( file, Path.Combine( typed, $"{n++}.cs" ) );
			}
		var examples = group.CreateCompiler( "local.examples", typed, new Compiler.Configuration() );
		examples.AddReference( compiler );
		examples.GeneratedCode.AppendLine( "global using static Sandbox.Internal.GlobalGameNamespace;" );
		examples.GeneratedCode.AppendLine( "global using Sandbox; global using System.Collections.Generic; global using System.Linq;" );
		var built = await group.BuildAsync();
		foreach ( var d in group.BuildResult.Diagnostics.Where( x => x.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error ) ) Console.WriteLine( d );
		Console.WriteLine( $"C# pass: {n} files {(built ? "PASS" : "FAIL")}" );
		var extender = Assembly.Load( compiler.Output.AssemblyData );

		var library = new TypeLibrary();
		library.AddIntrinsicTypes();
		library.AddAssembly( typeof( TypeLibrary ).Assembly, false );
		library.AddAssembly( typeof( Vector3 ).Assembly, false );
		library.AddAssembly( typeof( Scene ).Assembly, false );
		library.AddAssembly( extender, true );
		GlobalContext.Current = GlobalContext.Game = new GlobalContext { TypeLibrary = library, UISystem = new UISystem(), ReplaceScriptAssembly = ( old, next ) => null };
		GlobalToolsNamespace.EditorTypeLibrary = new TypeLibrary();
		GlobalToolsNamespace.EditorTypeLibrary.AddIntrinsicTypes();

		var files = new Dictionary<string, string>( StringComparer.Ordinal );
		foreach ( var addon in addons )
		{
			var assets = Path.Combine( addon, "Assets" );
			foreach ( var file in Directory.GetFiles( assets, "*.csx", SearchOption.AllDirectories ) )
				files[Path.GetRelativePath( assets, file ).Replace( '\\', '/' ).ToLowerInvariant()] = File.ReadAllText( file );
		}

		files["zz/smoke.csx"] = File.ReadAllText( smoke );
		var result = Game.Scripting.LoadFiles( files );
		foreach ( var e in result.Diagnostics ) Console.WriteLine( $"{e.ResourcePath}({e.Line},{e.Column}): {e.Message}" );
		Console.WriteLine( $"{files.Count} scripts, success={result.Success}, {result.Diagnostics.Count} diagnostics" );
		if ( !result.Success || result.Diagnostics.Count > 0 ) return 1;

		var run = Game.Scripting.CreateScript( "return Smoke.Run();" );
		var failures = run.RunAndReturn<string>();
		if ( run.LastError is not null ) failures = run.LastError.Message;
		Console.WriteLine( string.IsNullOrEmpty( failures ) ? "Smoke: PASS" : "Smoke: FAIL " + failures );
		return string.IsNullOrEmpty( failures ) ? 0 : 1;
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
