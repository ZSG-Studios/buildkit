// Compiles the Extender's Code folder with the engine's own game compiler, whitelist included, without starting
// the engine. Usage: Compile <engine managed folder> <Code folder>
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Sandbox;

var managed = Path.GetFullPath( args[0] );
AssemblyLoadContext.Default.Resolving += ( context, name ) =>
{
	var path = Path.Combine( managed, name.Name + ".dll" );
	return File.Exists( path ) ? context.LoadFromAssemblyPath( path ) : null;
};

return await Build.Run( managed, Path.GetFullPath( args[1] ) );

static class Build
{
	public static async Task<int> Run( string managed, string code )
	{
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

		var success = await group.BuildAsync();
		foreach ( var diagnostic in group.BuildResult.Diagnostics.Where( x => x.Severity == DiagnosticSeverity.Error ) )
			Console.WriteLine( diagnostic );
		if ( compiler.Output?.Exception is { } exception )
			Console.WriteLine( exception );

		Console.WriteLine( success ? "PASS Extender compiles." : "FAIL Extender does not compile." );
		return success ? 0 : 1;
	}

	sealed class References( string managed ) : ICompileReferenceProvider
	{
		readonly Dictionary<string, string> paths = Directory.GetFiles( managed, "*.dll", SearchOption.AllDirectories )
			.GroupBy( Path.GetFileNameWithoutExtension, StringComparer.OrdinalIgnoreCase )
			.ToDictionary( x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase );
		readonly Dictionary<string, PortableExecutableReference> cache = new( StringComparer.OrdinalIgnoreCase );

		public PortableExecutableReference Lookup( string reference )
		{
			lock ( cache )
			{
				if ( cache.TryGetValue( reference, out var cached ) ) return cached;
				if ( !paths.TryGetValue( reference, out var path ) ) return null;
				return cache[reference] = MetadataReference.CreateFromFile( path );
			}
		}
	}
}
