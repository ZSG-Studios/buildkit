using System.Diagnostics;

namespace Buildkit.Extender;

/// <summary>
/// A released Extender holds none of Sandbox's assets: it reads them from the Sandbox every player has installed.
/// Only a release has <see cref="StartScene"/> (tools/New-ExtenderRelease.ps1 puts it in and makes it the start
/// scene), so the working project, which has its own copies, never does any of this.
///
/// The host or server mounts Sandbox in the first scene, reads it over a few frames and then opens the scene that was
/// asked for. The engine has a joining player mount it too; there it is read at once, just before the world arrives.
/// </summary>
internal sealed class InstalledSandbox : GameObjectSystem<InstalledSandbox>, ISceneLoadingEvents
{
	const string Ident = "facepunch.sandbox";
	const string StartScene = "scenes/extender_start.scene";
	const string SandboxScene = "scenes/sandbox.scene";

	const string Missing = "Sandbox's files were not found. Sandbox Extender uses the Sandbox that comes with s&box: check that it is installed, then start again.";

	/// <summary>How long one frame may read before the loading screen is drawn again.</summary>
	const double FrameSeconds = 0.05;

	internal static SandboxReader Reader { get; private set; }

	static string _failure;
	static bool _finished;
	static int _reads;
	static bool _opening;
	static RealTimeUntil _showProblems;

	string _next;

	// The launched map has been named in this load of the scene. A later additive load must not undo a map change.
	bool _named = true;

	// Held by this game's scene, never static: a read left over from a game that ended is not waited for.
	Task _loading;

	static bool Has( string path ) => FileSystem.Mounted?.FileExists( path + "_c" ) ?? false;

	static bool Wanted => Has( StartScene );

	// The engine forgets every resource when a game ends, but this class can outlive that in the editor.
	// It also reads the definitions again, which drops what they were given.
	static bool Ready => Reader?.AnyModel is { } model && Has( SandboxScene ) && ReferenceEquals( Model.Load( model.ResourcePath ), model ) && Reader.DefinitionsHold;

	/// <summary>
	/// Sandbox's files are not all in, or its scene isn't open yet, so no lobby should open: also after a read that failed
	/// or stopped partway.
	/// </summary>
	internal static bool Waiting => Wanted && (!Read || Game.ActiveScene?.GetSystem<InstalledSandbox>()?._next is not null);

	static bool Read => _finished && Ready;

	public InstalledSandbox( Scene scene ) : base( scene )
	{
		if ( scene.IsEditor ) return;
		Listen( Stage.StartUpdate, -1000, Tick, "InstalledSandbox" );
		Listen( Stage.SceneLoaded, 0, NameLaunchedMap, "InstalledSandbox map" );

		// Nothing can be awaited here: the host's objects are made right after this.
		if ( Networking.IsClient && Wanted && !Read )
		{
			if ( Has( SandboxScene ) ) ReadNow();
			else Fail( Missing );
		}
	}

	Task ISceneLoadingEvents.OnLoad( Scene scene, SceneLoadOptions options, LoadingContext context )
	{
		if ( scene.IsEditor || options.IsAdditive || scene != Game.ActiveScene || Networking.IsClient || !Wanted ) return Task.CompletedTask;

		_named = false;

		// Opened from here, right after a read: never read and open it again, or it would go on forever.
		var opening = _opening;
		_opening = false;
		if ( opening ) return Task.CompletedTask;

		// The start scene stands for Sandbox's own, also when a game starts again with everything still read. A map opens it
		// too (MapStartupScene): then the target names the map, and Sandbox's scene loads it from the launch arguments.
		// Anything else, such as a map that is a scene, only opens again if it came before the files were read.
		var target = options.Target ?? scene.Source?.ResourcePath;
		var start = scene.Source?.ResourcePath?.EndsWith( StartScene, StringComparison.OrdinalIgnoreCase ) ?? false;
		var read = Read;
		_next = start ? SandboxScene : read ? null : target ?? SandboxScene;
		if ( read ) return Task.CompletedTask;

		context.Title = "Loading Sandbox's files";
		return _loading is { IsCompleted: false } ? _loading : _loading = LoadAsync( scene );
	}

	/// <summary>
	/// Steam's s&box of 18 December (fixed in the engine a day later) loads the map named in the scene over the launched
	/// one if the scene updates meanwhile, and then the game ends. With both names the same it has no reason to. This runs
	/// before the scene's first update; any earlier, its components don't have their values yet.
	/// </summary>
	void NameLaunchedMap()
	{
		if ( _named ) return;
		_named = true;
		if ( LaunchArguments.Map is not { Length: > 0 } launch ) return;

		foreach ( var map in Scene.Components.GetAll<MapInstance>( FindMode.EverythingInSelfAndDescendants ).Where( x => x.UseMapFromLaunch && !x.IsLoaded ) )
			map.MapName = launch;
	}

	static async Task<BaseFileSystem> MountAsync()
	{
		var package = await Package.FetchAsync( Ident, false );
		return package is null ? null : await package.MountAsync();
	}

	async Task LoadAsync( Scene scene )
	{
		_failure = null;
		_finished = false;
		var read = ++_reads;
		// A newer read has started, or the game this one was for has ended.
		bool Stale() => read != _reads || !scene.IsValid() || Game.ActiveScene != scene;
		var time = Stopwatch.StartNew();
		try
		{
			var sandbox = await MountAsync();
			if ( Stale() ) return;
			if ( sandbox is null || !Has( SandboxScene ) )
			{
				Fail( Missing );
				return;
			}

			var mounted = time.Elapsed.TotalSeconds;
			var reader = Reader = new SandboxReader();
			var frame = Stopwatch.StartNew();
			var stages = new Dictionary<string, double>();
			var last = time.Elapsed.TotalSeconds;
			foreach ( var stage in reader.Steps( sandbox ) )
			{
				stages[stage] = stages.GetValueOrDefault( stage ) + time.Elapsed.TotalSeconds - last;
				if ( frame.Elapsed.TotalSeconds > FrameSeconds )
				{
					LoadingScreen.Title = "Loading Sandbox's files";
					LoadingScreen.Subtitle = stage;
					await Task.Yield();
					if ( Stale() ) return;
					frame.Restart();
				}
				last = time.Elapsed.TotalSeconds;
			}
			LoadingScreen.Subtitle = "";
			Finish( $"mounted in {mounted:0.00} s, read in {time.Elapsed.TotalSeconds - mounted:0.00} s ({string.Join( ", ", stages.Select( x => $"{x.Key.ToLowerInvariant()} {x.Value:0.00}" ) )})" );
		}
		catch ( Exception e )
		{
			if ( Stale() ) return;
			Log.Error( e );
			Fail( "Sandbox's files could not be loaded. The console has the reason." );
		}
	}

	void ReadNow()
	{
		_failure = null;
		_finished = false;
		_reads++;
		var time = Stopwatch.StartNew();
		try
		{
			// Mounted already, so this answers at once. If it ever doesn't, everything mounted holds Sandbox's files too.
			var mount = MountAsync();
			Reader = new SandboxReader();
			foreach ( var _ in Reader.Steps( mount.IsCompletedSuccessfully && mount.Result is { } sandbox ? sandbox : FileSystem.Mounted ) ) { }
			Finish( $"read in {time.Elapsed.TotalSeconds:0.00} s" );
		}
		catch ( Exception e )
		{
			Log.Error( e );
			Fail( "Sandbox's files could not be loaded. The console has the reason." );
		}
	}

	void Finish( string times )
	{
		Log.Info( $"Installed Sandbox: {Reader.Summary}, {times}." );
		_finished = Reader.AnyModel is not null;
		if ( !_finished ) Fail( "Sandbox's files could not be read. The console has the reason." );
		if ( Reader.Problems.Count > 0 )
		{
			_showProblems = 12;
			Log.Warning( $"Installed Sandbox: {Reader.Problems.Count} files could not be read:\n{string.Join( "\n", Reader.Problems.Take( 40 ) )}" );
		}
		if ( Application.IsHeadless ) return;

		_ = Reader.PublishSoundPaths();

		// The Builder page asks for this picture while the code starts, before the material is there, and would keep it empty.
		if ( Texture.Find( $"thumb:{BuilderCatalog.DefaultMaterial}" ) is { Width: <= 1 } ) _ = ResourceLibrary.RebuildThumbnailAsync( BuilderCatalog.DefaultMaterial );
	}

	void Fail( string message )
	{
		_failure = message;
		Log.Warning( message );
	}

	void Tick()
	{
		if ( Scene != Game.ActiveScene ) return;

		if ( _next is { } next && (_loading is null || _loading.IsCompleted) )
		{
			_next = null;
			if ( _failure is null ) Open( next );
			return;
		}

		var text = _failure ?? (_showProblems > 0 && Reader is { Problems.Count: > 0 } reader
			? $"{reader.Problems.Count} of Sandbox's files could not be read. The console lists them." : null);
		if ( text is null || Application.IsHeadless || !Scene.Camera.IsValid() ) return;

		using var hud = Scene.Camera.BeginHud();
		hud.TextStyle = new TextStyle( "Poppins", 22, Color.White ) { Alignment = TextFlag.Center | TextFlag.WordWrap };
		var screen = Scene.Camera.ScreenRect;
		hud.Text( text, new Rect( screen.Width * 0.15f, screen.Height * 0.4f, screen.Width * 0.7f, screen.Height * 0.2f ) );
	}

	void Open( string target )
	{
		var options = new SceneLoadOptions();
		var found = ulong.TryParse( target, out var item ) ? options.SetScene( item ) : options.SetScene( target );
		_opening = found;
		if ( found && Game.ChangeScene( options ) ) return;

		_opening = false;
		Fail( $"Could not open {target}." );
	}
}
