using Sandbox.Mounting;
using Sandbox.Resources;
using System.Text.Json.Nodes;
using System.Threading;

namespace Buildkit.Extender;

/// <summary>
/// Turns the installed Sandbox's compiled files into engine resources, through the engine's own readers in
/// <see cref="Sandbox.Mounting"/>. Everything made is kept here, because the engine only remembers it weakly.
/// </summary>
internal sealed class SandboxReader : IModelSource, ITextureSource
{
	const string FallbackShader = "shaders/standard.shader";

	readonly Dictionary<string, Texture> _textures = new( StringComparer.OrdinalIgnoreCase );
	readonly Dictionary<string, Material> _materials = new( StringComparer.OrdinalIgnoreCase );
	readonly Dictionary<string, Model> _models = new( StringComparer.OrdinalIgnoreCase );
	readonly Dictionary<string, SoundFile> _sounds = new( StringComparer.OrdinalIgnoreCase );
	readonly Dictionary<uint, Surface> _surfaces = new();
	Dictionary<string, Sandbox.Animation.Graph> _graphs = new();

	/// <summary>What could not be read, one line each.</summary>
	internal List<string> Problems { get; } = new();

	internal string Summary => $"{_models.Count} models, {_materials.Count} materials, {_textures.Count} textures, {_sounds.Count} sounds, {_graphs.Count} animation graphs";

	SoundEvent _probe;

	/// <summary>The engine has not read the definitions again since we did.</summary>
	internal bool DefinitionsHold => _probe is null || _probe.IsValid && _probe.Sounds is { Count: > 0 } sounds && _sounds.ContainsValue( sounds[0] );

	internal Model AnyModel => _models.Values.FirstOrDefault( x => x.IsValid() && !x.IsError );
	internal Sandbox.Animation.Graph Graph( string path ) => path is null ? null : _graphs.GetValueOrDefault( Clean( path ) );
	internal Texture Texture( string path ) => path is null ? null : _textures.GetValueOrDefault( Clean( path ) );

	static string Clean( string path )
	{
		path = path.Replace( '\\', '/' ).TrimStart( '/' ).ToLowerInvariant();
		return path.EndsWith( "_c" ) ? path[..^2] : path;
	}

	/// <summary>A compiled file's bytes by its path without _c, or null.</summary>
	internal static byte[] Bytes( string path )
	{
		var file = Clean( path ) + "_c";
		return FileSystem.Mounted.FileExists( file ) ? FileSystem.Mounted.ReadAllBytes( file ).ToArray() : null;
	}

	void Failed( string path, Exception e ) => Problems.Add( $"{path}: {e.Message.Split( '\n' )[0]}" );

	/// <summary>
	/// The reading in order, one small step at a time, so the caller decides how often a frame is drawn.
	/// Later steps need the earlier ones: models use materials, definitions use everything.
	/// </summary>
	internal IEnumerable<string> Steps( BaseFileSystem sandbox )
	{
		var files = sandbox.FindFile( "", "*_c", true ).Select( Clean ).Distinct().ToArray();
		string[] Of( string type ) => files.Where( x => x.EndsWith( type ) ).ToArray();

		foreach ( var surface in ResourceLibrary.GetAll<Surface>() ) _surfaces[surface.NameHash] = surface;

		foreach ( var path in Of( ".vtex" ) ) { ResolveTexture( path ); yield return "Textures"; }
		foreach ( var path in Of( ".vmat" ) ) { ResolveMaterial( path ); yield return "Materials"; }
		foreach ( var path in Of( ".vmdl" ) ) { ReadModel( path ); yield return "Models"; }

		// A server without sound or picture makes no sounds.
		if ( !Application.IsHeadless )
			foreach ( var path in Of( ".vsnd" ) ) { ReadSound( path ); yield return "Sounds"; }

		try { _graphs = SandboxGraphs.Build( Bytes ) ?? new(); }
		catch ( Exception e ) { Failed( "animation graphs", e ); }
		yield return "Animations";

		// Definitions last: the engine read them before anything above existed, so they still point at nothing.
		foreach ( var path in files )
		{
			if ( ResourceLibrary.Get<GameResource>( path ) is not { } resource ) continue;
			ReadAgain( resource, path, sandbox );
			yield return "Definitions";
		}
	}

	public byte[] ReadDependency( string path )
	{
		var bytes = Bytes( path );
		if ( bytes is null ) Problems.Add( $"{path}: not found" );
		return bytes;
	}

	public Surface ResolveSurface( uint hash ) => _surfaces.GetValueOrDefault( hash ) ?? Surface.FindByName( "default" );

	public Texture ResolveTexture( string path )
	{
		path = Clean( path );
		if ( _textures.TryGetValue( path, out var texture ) ) return texture;

		// The engine's own textures load by path; only Sandbox's need reading.
		if ( Bytes( path ) is not { } bytes ) return Sandbox.Texture.Load( path, false );

		try
		{
			texture = CompiledTexture.Load( path, bytes );
			if ( texture is not null ) texture.EmbeddedResource = Reference( "texture", "sandbox_texture", path );
		}
		catch ( Exception e ) { Failed( path, e ); }
		return _textures[path] = texture;
	}

	public Material ResolveMaterial( string path )
	{
		path = Clean( path );
		if ( _materials.TryGetValue( path, out var material ) ) return material;
		if ( Bytes( path ) is not { } bytes ) return Material.Load( path );

		try
		{
			var data = CompiledResource.Read( bytes ).ReadData();
			var shader = data.GetValueOrDefault( "m_shaderName" ) as string;
			material = MakeMaterial( path, shader, data );
			if ( material is null || material.IsError )
			{
				Problems.Add( $"{path}: shader {shader} not usable" );
				material = MakeMaterial( path, FallbackShader, data );
			}
		}
		catch ( Exception e ) { Failed( path, e ); }
		return _materials[path] = material;
	}

	/// <summary>
	/// As <see cref="CompiledMaterial.Create"/>, but not anonymous: Material.Load finds it by its path.
	/// </summary>
	Material MakeMaterial( string path, string shader, Dictionary<string, object> data )
	{
		var material = Material.Create( path, shader, anonymous: false );
		if ( material is null ) return null;

		foreach ( var (name, value) in Pairs( data, "m_vectorParams", "m_value" ) ) material.Set( name, Vector( value ) );
		foreach ( var (name, value) in Pairs( data, "m_floatParams", "m_flValue" ) ) material.Set( name, Convert.ToSingle( value ) );
		foreach ( var (name, value) in Pairs( data, "m_intParams", "m_nValue" ) )
		{
			if ( name.StartsWith( "F_", StringComparison.OrdinalIgnoreCase ) ) material.SetFeature( name, Convert.ToInt32( value ) );
			else material.Set( name, Convert.ToInt32( value ) );
		}
		foreach ( var (name, value) in Pairs( data, "m_textureParams", "m_pValue" ) )
			if ( value is string { Length: > 0 } file && ResolveTexture( file ) is { } texture ) material.Set( name, texture );

		var attributes = material.Attributes;
		foreach ( var (name, value) in Pairs( data, "m_intAttributes", "m_nValue" ) ) attributes.Set( name, Convert.ToInt32( value ) );
		foreach ( var (name, value) in Pairs( data, "m_floatAttributes", "m_flValue" ) ) attributes.Set( name, Convert.ToSingle( value ) );
		foreach ( var (name, value) in Pairs( data, "m_vectorAttributes", "m_value" ) ) attributes.Set( name, Vector( value ) );
		foreach ( var (name, value) in Pairs( data, "m_stringAttributes", "m_value" ) ) if ( value is string text ) attributes.Set( name, text );
		foreach ( var (name, value) in Pairs( data, "m_textureAttributes", "m_pValue" ) )
			if ( value is string { Length: > 0 } file && ResolveTexture( file ) is { } texture ) attributes.Set( name, texture );
		return material;
	}

	static IEnumerable<(string Name, object Value)> Pairs( Dictionary<string, object> data, string list, string value )
	{
		if ( data.GetValueOrDefault( list ) is not object[] entries ) yield break;

		// The engine uses the first value of a name.
		var seen = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		foreach ( var entry in entries.OfType<Dictionary<string, object>>() )
			if ( entry.GetValueOrDefault( "m_name" ) is string name && entry.GetValueOrDefault( value ) is { } found && seen.Add( name ) )
				yield return (name, found);
	}

	static Vector4 Vector( object value )
	{
		var parts = ((System.Collections.IEnumerable)value).Cast<object>().Select( Convert.ToSingle ).ToArray();
		float At( int i ) => i < parts.Length ? parts[i] : 0;
		return new Vector4( At( 0 ), At( 1 ), At( 2 ), At( 3 ) );
	}

	void ReadModel( string path )
	{
		try { _models[path] = CompiledModel.Load( path, Bytes( path ), this ); }
		catch ( Exception e ) { Failed( path, e ); }
	}

	void ReadSound( string path )
	{
		try
		{
			var sound = CompiledSound.Read( Bytes( path ) );
			_sounds[path] = sound.Format == SoundFormat.Opus
				? sound.CreateFromOpusPackets( $"installed_sandbox/{path}", Packets( sound ), Skip( sound ) )
				: sound.Create( path );
		}
		catch ( Exception e ) { Failed( path, e ); }
	}

	/// <summary>The seek table holds byte and sample offsets in turn, with an end entry.</summary>
	static List<ReadOnlyMemory<byte>> Packets( CompiledSound sound )
	{
		var seek = sound.SeekTable;
		var packets = new List<ReadOnlyMemory<byte>>();
		for ( var i = 0; i + 3 < seek.Length; i += 2 )
			if ( seek[i + 2] > seek[i] ) packets.Add( sound.Samples.Slice( (int)seek[i], (int)(seek[i + 2] - seek[i]) ) );
		return packets;
	}

	static int Skip( CompiledSound sound ) => sound.WaveHeader.Length >= 4 ? BitConverter.ToInt32( sound.WaveHeader ) : 0;

	/// <summary>
	/// Puts the Opus sounds under Sandbox's own paths too. The engine asked for them before Sandbox's files could be
	/// read and keeps that failed answer; only a sound that isn't Opus replaces it, so they go in as plain samples.
	/// Sandbox's own sounds don't wait for this: they play through their events, which have the sounds already.
	/// </summary>
	internal async Task PublishSoundPaths()
	{
		foreach ( var (path, made) in _sounds.ToArray() )
		{
			if ( !made.IsValid() || made.ResourcePath == path ) continue;
			try
			{
				var layout = CompiledResource.Read( Bytes( path ) ).GetBlock( "DATA" ).ToArray();
				var samples = await made.GetSamplesInterleavedAsync();
				if ( samples is not { Length: > 0 } ) { Problems.Add( $"{path}: no samples" ); continue; }

				var loopStart = layout.Length >= 8 ? BitConverter.ToInt32( layout, 4 ) : -1;
				var loopEnd = layout.Length >= 48 ? BitConverter.ToInt32( layout, 44 ) : 0;
				CompiledSound.Read( PlainSound( samples, made.Channels, made.Rate, loopStart, loopEnd ) ).Create( path );
			}
			catch ( Exception e ) { Failed( path, e ); }
			await Task.Yield();
		}
	}

	/// <summary>A compiled sound of 16-bit samples: a resource header, one DATA block and the samples.</summary>
	static byte[] PlainSound( short[] samples, int channels, int rate, int loopStart, int loopEnd )
	{
		const int Header = 80, Data = 28;
		var file = new byte[Header + samples.Length * 2];
		void Put( int at, int value ) => BitConverter.GetBytes( value ).CopyTo( file, at );

		var count = samples.Length / channels;
		Put( 0, Header );
		Put( 4, 12 | 4 << 16 );           // header version 12, sound version 4
		Put( 8, 8 );                      // the block table follows
		Put( 12, 1 );
		"DATA"u8.CopyTo( file.AsSpan( 16 ) );
		Put( 20, Data - 20 );             // offsets count from their own place
		Put( 24, 48 );
		Put( Data, rate | channels << 24 ); // format 0: 16-bit samples
		Put( Data + 4, loopStart );
		Put( Data + 8, count );
		BitConverter.GetBytes( count / (float)rate ).CopyTo( file, Data + 12 );
		Put( Data + 28, samples.Length * 2 );
		Put( Data + 44, loopEnd );
		Buffer.BlockCopy( samples, 0, file, Header, samples.Length * 2 );
		return file;
	}

	void ReadAgain( GameResource resource, string path, BaseFileSystem sandbox )
	{
		try
		{
			// The text beside the compiled file, or for the few without one, the same text inside it.
			var node = Parse( sandbox.FileExists( path ) ? sandbox.ReadAllText( path ) : CompiledText( path ) );

			if ( resource is SoundEvent sound )
			{
				if ( node["Sounds"] is JsonArray files && _sounds.Count > 0 )
				{
					sound.Sounds = files.Select( x => PathOf( x ) is { } file ? _sounds.GetValueOrDefault( Clean( file ) ) ?? SoundFile.Load( file ) : null ).Where( x => x is not null ).ToList();
					if ( _probe is null && sound.Sounds.Count > 0 && _sounds.ContainsValue( sound.Sounds[0] ) ) _probe = sound;
				}
				return;
			}

			NamePictures( node, path );
			Point( node );
			resource.LoadFromJson( node.ToJsonString( new System.Text.Json.JsonSerializerOptions { MaxDepth = 512 } ) );
		}
		catch ( Exception e ) { Failed( path, e ); }
	}

	string CompiledText( string path ) => System.Text.Encoding.UTF8.GetString( CompiledResource.Read( Bytes( path ) ).GetBlock( "DATA" ).ToArray() ).TrimEnd( '\0' );

	JsonNode Parse( string text ) => JsonNode.Parse( text, null, new System.Text.Json.JsonDocumentOptions { MaxDepth = 512 } );

	/// <summary>
	/// A picture made from settings inside a definition has its finished texture beside it in Sandbox. Some texts don't
	/// name it; the compiled file always does, with the same pictures in the same order.
	/// </summary>
	void NamePictures( JsonNode node, string path )
	{
		var pictures = Pictures( node ).ToArray();
		if ( pictures.All( x => PathOf( x["compiled"] ) is not null ) || Bytes( path ) is null ) return;

		var finished = Pictures( Parse( CompiledText( path ) ) ).ToArray();
		if ( finished.Length != pictures.Length ) return;
		for ( var i = 0; i < pictures.Length; i++ )
			if ( PathOf( pictures[i]["compiled"] ) is null ) pictures[i]["compiled"] = PathOf( finished[i]["compiled"] );
	}

	IEnumerable<JsonObject> Pictures( JsonNode node )
	{
		if ( node is JsonObject item )
		{
			if ( PathOf( item["$compiler"] ) == "texture" ) yield return item;
			foreach ( var (_, value) in item )
				foreach ( var found in Pictures( value ) ) yield return found;
		}
		else if ( node is JsonArray list )
		{
			foreach ( var value in list )
				foreach ( var found in Pictures( value ) ) yield return found;
		}
	}

	static string PathOf( JsonNode node ) => node switch
	{
		JsonValue value when value.TryGetValue<string>( out var text ) => text,
		JsonObject item when item["Path"] is JsonValue value && value.TryGetValue<string>( out var text ) => text,
		_ => null
	};

	/// <summary>
	/// Makes a definition's references work without Sandbox's files on disk: asset ids go, because the editor would
	/// look them up, and textures and our own animation graphs, which nothing finds by path, are named through our
	/// generators.
	/// </summary>
	void Point( JsonNode node )
	{
		if ( node is JsonObject item )
		{
			if ( item["Id"] is JsonValue && item["Path"] is JsonValue ) item.Remove( "Id" );

			foreach ( var (key, value) in item.ToArray() )
			{
				// Its finished texture could not be read: made from its settings again.
				if ( key == "compiled" && PathOf( value ) is not null ) item[key] = null;
				else if ( Replacement( value ) is { } reference ) item[key] = reference;
				else Point( value );
			}
		}
		else if ( node is JsonArray list )
		{
			for ( var i = 0; i < list.Count; i++ )
			{
				if ( Replacement( list[i] ) is { } reference ) list[i] = reference;
				else Point( list[i] );
			}
		}
	}

	JsonNode Replacement( JsonNode value )
	{
		// A picture made from settings is replaced as a whole by its finished texture. Left as it is, the engine names
		// that file when the definition is copied, and then looks for it where Sandbox's files are not.
		if ( (PathOf( value ) ?? PathOf( (value as JsonObject)?["compiled"] )) is not { } path ) return null;

		if ( path.EndsWith( ".ag", StringComparison.OrdinalIgnoreCase ) && Graph( path ) is { } graph )
		{
			// One of the engine's own graphs loads by its path.
			if ( graph.ResourcePath?.EndsWith( ".ag", StringComparison.OrdinalIgnoreCase ) ?? false ) return graph.ResourcePath;
			return Json.ToNode( Reference( "graph", "sandbox_graph", path ) );
		}

		if ( path.EndsWith( ".vtex", StringComparison.OrdinalIgnoreCase ) && Texture( path ) is not null )
			return Json.ToNode( Reference( "texture", "sandbox_texture", path ) );
		return null;
	}

	/// <summary>How a graph or texture of ours is written into a definition, a copy or a network message.</summary>
	internal static EmbeddedResource Reference( string kind, string generator, string path ) => new()
	{
		ResourceCompiler = kind,
		ResourceGenerator = generator,
		Data = new JsonObject { ["Path"] = Clean( path ) }
	};
}

/// <summary>Finds an animation graph made for one of Sandbox's, by Sandbox's path.</summary>
[ClassName( "sandbox_graph" )]
public sealed class SandboxGraphReference : ResourceGenerator<Sandbox.Animation.Graph>
{
	public string Path { get; set; }

	public override bool UseMemoryCache => false;

	public override Sandbox.Animation.Graph Create( Options options )
	{
		var graph = InstalledSandbox.Reader?.Graph( Path );
		if ( graph is not null ) graph.EmbeddedResource ??= SandboxReader.Reference( "graph", "sandbox_graph", Path );
		return graph;
	}

	public override ValueTask<Sandbox.Animation.Graph> CreateAsync( Options options, CancellationToken token ) => new( Create( options ) );
}

/// <summary>Finds one of the installed Sandbox's textures by its path.</summary>
[ClassName( "sandbox_texture" )]
public sealed class SandboxTextureReference : ResourceGenerator<Texture>
{
	public string Path { get; set; }

	public override bool UseMemoryCache => false;

	public override Texture Create( Options options ) => InstalledSandbox.Reader?.Texture( Path );
	public override ValueTask<Texture> CreateAsync( Options options, CancellationToken token ) => new( Create( options ) );
}
