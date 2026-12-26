using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Sandbox;

// Scripts may use only some types and members of the engine and of .NET, and the script engine refuses one when its line
// first runs ("Task.Result is unavailable to scripts"). This finds every one the scripts name and asks the engine's own
// script runtime, so there is no list to keep here. It reads names, not overloads, operators or indexers.
static class ScriptMembers
{
	const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

	/// <summary>Prints each type or member scripts can't use, by file and line. True when there is none.</summary>
	public static bool Check( Dictionary<string, string> files, byte[] gameCode, string managed, string usings )
	{
		var resolver = typeof( ScriptSystem ).GetField( "_resolver", Hidden )?.GetValue( Game.Scripting );
		var runtime = typeof( ScriptSystem ).GetField( "_runtime", Hidden )?.GetValue( Game.Scripting );
		var asks = new[] { typeof( Type ), typeof( List<MemberInfo> ) };
		var open = resolver?.GetType().GetMethod( "GetMembers", asks );
		var inherited = resolver?.GetType().GetMethod( "GetBaseMembers", asks );
		var extensions = runtime?.GetType().GetMethod( "GetExtensionMethods", Hidden, new[] { typeof( string ) } );
		var globals = runtime?.GetType().GetMethod( "GetGlobalStaticMembers", Hidden, Type.EmptyTypes );
		var resolves = runtime?.GetType().GetMethods( Hidden ).Where( x => x.Name is "ResolveType" or "ResolveTypeFallback" && x.GetParameters().Length == 2 ).ToArray();
		if ( open is null || inherited is null || extensions is null || globals is null || resolves.Length != 2 )
		{
			Console.WriteLine( "FAIL script members: this engine's script runtime can't be asked" );
			return false;
		}

		var known = new Dictionary<(MethodInfo, Type), HashSet<string>>();
		bool Has( MethodInfo ask, Type type, string member )
		{
			if ( type is null ) return false;
			if ( !known.TryGetValue( (ask, type), out var names ) )
			{
				var members = new List<MemberInfo>();
				ask.Invoke( resolver, new object[] { type, members } );
				known[(ask, type)] = names = members.Select( x => x.Name ).ToHashSet();
			}
			return names.Contains( member );
		}
		bool Allows( Type type, string member ) => Has( open, type, member );
		// C# may pick another class's extension of the same name than the script engine does.
		bool Extends( string member ) => ((MethodInfo[])extensions.Invoke( runtime, new object[] { member } )).Length > 0;
		// A script binds to the object it gets, which can offer what its declared type does not.
		var derived = new Dictionary<(Type, string), bool>();
		var engineKinds = AppDomain.CurrentDomain.GetAssemblies().Where( x => x.GetName().Name.StartsWith( "Sandbox." ) ).SelectMany( Kinds ).ToArray();
		bool Offers( Type type, string member )
		{
			if ( derived.TryGetValue( (type, member), out var found ) ) return found;
			return derived[(type, member)] = !type.IsGenericType && !type.IsSealed && engineKinds.Any( x => x != type && type.IsAssignableFrom( x ) && !x.ContainsGenericParameters && Allows( x, member ) );
		}
		static Type[] Kinds( Assembly assembly )
		{
			try { return assembly.GetTypes(); }
			catch ( ReflectionTypeLoadException e ) { return e.Types.Where( x => x is not null ).ToArray(); }
		}
		var global = ((MemberInfo[])globals.Invoke( runtime, null )).Select( x => x.Name ).ToHashSet();
		var types = new Dictionary<string, bool>();
		bool Names( Type type )
		{
			if ( type.IsGenericType ) type = type.GetGenericTypeDefinition();
			var name = type.FullName.Replace( '+', '.' );
			if ( types.TryGetValue( name, out var found ) ) return found;
			return types[name] = resolves.Any( x =>
			{
				try { return x.Invoke( runtime, new object[] { name, Enum.ToObject( x.GetParameters()[1].ParameterType, 0 ) } ) is not null; }
				catch ( TargetInvocationException ) { return false; }
			} );
		}

		// Controls: a check that can't tell these apart proves nothing.
		if ( !Allows( typeof( List<int> ), "Add" ) || !Allows( typeof( GameObject ), "WorldPosition" ) || Allows( typeof( System.Threading.Tasks.Task<bool> ), "Result" )
			|| !Offers( typeof( ITagSet ), "Has" ) || !Extends( "Where" ) || Extends( "AsParallel" )
			|| !Has( inherited, typeof( Component ), "OnUpdate" ) || !Names( typeof( GameObject ) ) || Names( typeof( File ) ) )
		{
			Console.WriteLine( "FAIL script members: blind" );
			return false;
		}

		var parse = CSharpParseOptions.Default.WithLanguageVersion( LanguageVersion.Preview ).WithPreprocessorSymbols( "SANDBOX", "SERVER" );
		var trees = files.Select( x => CSharpSyntaxTree.ParseText( x.Value, parse, x.Key ) ).Append( CSharpSyntaxTree.ParseText( usings, parse, "usings" ) ).ToArray();
		var framework = ((string)AppContext.GetData( "TRUSTED_PLATFORM_ASSEMBLIES" )).Split( Path.PathSeparator )
			.Where( x => Path.GetFileName( x ).StartsWith( "System." ) || Path.GetFileName( x ) is "mscorlib.dll" or "netstandard.dll" );
		var engine = Directory.GetFiles( managed, "*.dll" ).Where( x => Path.GetFileName( x ).StartsWith( "Sandbox." ) || Path.GetFileName( x ).StartsWith( "Microsoft.AspNetCore." ) );
		var references = framework.Concat( engine ).GroupBy( Path.GetFileName ).Select( x => (MetadataReference)MetadataReference.CreateFromFile( x.First() ) )
			.Append( MetadataReference.CreateFromImage( gameCode ) );
		var compilation = CSharpCompilation.Create( "typed", trees, references, new CSharpCompilationOptions( OutputKind.ConsoleApplication ) );

		var assemblies = AppDomain.CurrentDomain.GetAssemblies().GroupBy( x => x.GetName().Name ).ToDictionary( x => x.Key, x => x.Last() );
		Type Real( ITypeSymbol type )
		{
			// One of our own classes offers what its engine base does.
			while ( type is INamedTypeSymbol own && own.Locations.Any( x => x.IsInSource ) ) type = own.TypeKind == TypeKind.Interface ? null : own.BaseType;
			if ( type is null or ITypeParameterSymbol ) return typeof( object );
			if ( type is IArrayTypeSymbol array ) return array.Rank == 1 ? Real( array.ElementType )?.MakeArrayType() : null;
			if ( type is not INamedTypeSymbol named || named.TypeKind == TypeKind.Error ) return null;

			var arguments = new List<ITypeSymbol>();
			var name = named.MetadataName;
			for ( var at = named; at is not null; at = at.ContainingType )
			{
				arguments.InsertRange( 0, at.TypeArguments );
				if ( at.ContainingType is { } outer ) name = outer.MetadataName + "+" + name;
				else if ( !at.ContainingNamespace.IsGlobalNamespace ) name = at.ContainingNamespace.ToDisplayString() + "." + name;
			}
			var real = assemblies.TryGetValue( named.ContainingAssembly.Name, out var assembly ) ? assembly.GetType( name ) : null;
			real ??= Type.GetType( name ) ?? Type.GetType( name + ", " + named.ContainingAssembly.Name );
			if ( real is null || !real.IsGenericTypeDefinition ) return real;
			try { return real.MakeGenericType( arguments.Select( x => Real( x ) ?? typeof( object ) ).ToArray() ); }
			catch ( ArgumentException ) { return null; }
		}
		static bool Ours( ISymbol symbol ) => symbol.Locations.Any( x => x.IsInSource );

		var asked = 0;
		var unread = 0;
		var refused = new SortedSet<string>( StringComparer.Ordinal );
		foreach ( var tree in trees.SkipLast( 1 ) )
		{
			var model = compilation.GetSemanticModel( tree );
			void Refuse( SyntaxNode at, string what ) => refused.Add( $"{tree.FilePath}({tree.GetLineSpan( at.Span ).StartLinePosition.Line + 1}): {what}" );

			foreach ( var node in tree.GetRoot().DescendantNodes( x => x is not (AttributeListSyntax or UsingDirectiveSyntax) ) )
			{
				if ( Form( model, node ) is { } form ) Refuse( node, form );
				if ( node is BaseObjectCreationExpressionSyntax create )
				{
					var made = model.GetTypeInfo( create ).Type;
					// A struct's empty constructor and a type parameter's have no member to ask for.
					if ( made is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } || Ours( made ) || made.IsTupleType ) continue;
					if ( made.IsValueType && create.ArgumentList is null or { Arguments.Count: 0 } ) continue;
					var makes = Real( made );
					if ( makes is null ) { unread++; continue; }
					asked++;
					if ( !Allows( makes, ".ctor" ) ) Refuse( create, "new " + made.ToDisplayString() );
					continue;
				}

				if ( node is not SimpleNameSyntax name ) continue;
				if ( name.Ancestors().OfType<InvocationExpressionSyntax>().Any( x => x.Expression is IdentifierNameSyntax { Identifier.Text: "nameof" } ) ) continue;
				var info = model.GetSymbolInfo( name );
				var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
				if ( symbol is null || Ours( symbol ) ) continue;

				if ( symbol is INamedTypeSymbol { TypeKind: not (TypeKind.Error or TypeKind.Dynamic) } type )
				{
					if ( name.IsVar || type.IsTupleType || type.IsAnonymousType ) continue;
					var real = Real( type );
					if ( real is null ) { unread++; continue; }
					asked++;
					if ( !Names( real ) ) Refuse( name, "type " + type.ToDisplayString() );
					continue;
				}

				if ( symbol is IMethodSymbol { MethodKind: not (MethodKind.Ordinary or MethodKind.ReducedExtension) } or not (IMethodSymbol or IPropertySymbol or IFieldSymbol) ) continue;
				if ( symbol.ContainingType is not { } owner || owner.TypeKind == TypeKind.Enum || owner.IsTupleType || owner.IsAnonymousType ) continue;

				var home = Real( owner );
				if ( home is null ) { unread++; continue; }
				asked++;
				if ( symbol is IMethodSymbol { IsExtensionMethod: true } or IMethodSymbol { MethodKind: MethodKind.ReducedExtension } && Extends( symbol.Name ) ) continue;
				if ( Allows( home, symbol.Name ) ) continue;

				var on = name.Parent switch
				{
					MemberAccessExpressionSyntax access when access.Name == name => access.Expression,
					MemberBindingExpressionSyntax binding => binding.FirstAncestorOrSelf<ConditionalAccessExpressionSyntax>()?.Expression,
					_ => null
				};
				if ( on is null or BaseExpressionSyntax or ThisExpressionSyntax )
				{
					// Our own class uses what it inherits, or one of the functions every script has.
					if ( on is null && symbol.IsStatic && global.Contains( symbol.Name ) ) continue;
					var self = name.FirstAncestorOrSelf<TypeDeclarationSyntax>() is { } inside ? Real( model.GetDeclaredSymbol( inside ) ) : null;
					if ( Allows( self, symbol.Name ) || Has( inherited, self, symbol.Name ) || Has( inherited, home, symbol.Name ) ) continue;
				}
				else if ( !symbol.IsStatic && (Allows( Real( model.GetTypeInfo( on ).Type ), symbol.Name ) || ((symbol.IsAbstract || symbol.IsVirtual || symbol.IsOverride) && Offers( home, symbol.Name ))) ) continue;
				Refuse( name, $"{owner.ToDisplayString()}.{symbol.Name}" );
			}
		}
		foreach ( var line in refused ) Console.WriteLine( $"refused member: {line} is unavailable to scripts" );
		var good = refused.Count == 0 && asked > 0;
		Console.WriteLine( $"{(good ? "PASS" : "FAIL")} script members: {asked} uses checked, {refused.Count} refused, {unread} not read" );
		return good;
	}

	// Forms C# takes and the script engine refuses when the line first runs. Each was tried in the engine itself.
	static string Form( SemanticModel model, SyntaxNode node )
	{
		static bool Optional( ITypeSymbol type ) => type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
		// A null written in the call has no type there. One held in a variable, a member or a method's answer does.
		static bool Untyped( ExpressionSyntax value ) => value switch
		{
			LiteralExpressionSyntax literal => literal.Token.Text is "null" or "default",
			ParenthesizedExpressionSyntax inner => Untyped( inner.Expression ),
			ConditionalAccessExpressionSyntax => true,
			ConditionalExpressionSyntax either => Untyped( either.WhenTrue ) || Untyped( either.WhenFalse ),
			BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression } fallback => Untyped( fallback.Right ),
			_ => false
		};

		if ( node is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression or (int)SyntaxKind.NotEqualsExpression } compare
			&& !compare.Left.IsKind( SyntaxKind.NullLiteralExpression ) && !compare.Right.IsKind( SyntaxKind.NullLiteralExpression ) )
			foreach ( var side in new[] { compare.Left, compare.Right } )
				if ( model.GetTypeInfo( side ).Type is INamedTypeSymbol type && Optional( type ) && (type.TypeArguments[0].Name is "Color" or "Angles") )
					return $"{compare.OperatorToken.Text} on {type.ToDisplayString()} (use Equals)";

		// Mounts, and throws "This syntax is not supported" when the method is first called.
		if ( node is YieldStatementSyntax ) return "yield (return a list)";

		if ( node is not InvocationExpressionSyntax call ) return null;
		if ( call.Expression is IdentifierNameSyntax { Identifier.Text: "ReferenceEquals" } ) return "ReferenceEquals without object. in front";
		var info = model.GetSymbolInfo( call );
		if ( (info.Symbol ?? info.CandidateSymbols.FirstOrDefault()) is not IMethodSymbol method ) return null;
		var given = call.ArgumentList.Arguments;
		var fits = method.ContainingType.GetMembers( method.Name ).OfType<IMethodSymbol>()
			.Where( x => x.Parameters.Length >= given.Count && x.Parameters.Skip( given.Count ).All( p => p.IsOptional || p.IsParams ) ).ToArray();
		for ( var i = 0; i < given.Count; i++ )
			if ( Untyped( given[i].Expression ) && fits.Count( x => !x.Parameters[i].Type.IsValueType || Optional( x.Parameters[i].Type ) ) > 1 )
				return $"{method.Name} with a null of no type, which fits several of its forms";
		return null;
	}
}
