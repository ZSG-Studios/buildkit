/// <summary>Picker order is local. Saves and replication always use the event path.</summary>
public static class CircuitSounds
{
	public const int Count = 10;
	static readonly string[] names = new string[]
	{
		"Select", "Undo", "Spawn", "Flashlight switch", "Vehicle horn",
		"Engine start", "Heavy impact", "Flatline alarm", "Health pickup", "Engine stop"
	};
	static readonly string[] paths = new string[]
	{
		"sounds/ui/ui.select.sound",
		"sounds/ui/ui.undo.sound",
		"sounds/ui/ui.spawn.sound",
		"sounds/flashlight/flashlight-on.sound",
		"sounds/vehicles/buggy/horn.sound",
		"sounds/vehicles/buggy/engine_start.sound",
		"sounds/vehicles/buggy/impact_heavy.sound",
		"sounds/flatline.sound",
		"sounds/equip_health.sound",
		"sounds/vehicles/buggy/engine_stop.sound"
	};

	public static string Name( int index ) => index >= 0 && index < Count ? names[index] : null;
	public static string Path( int index ) => index >= 0 && index < Count ? paths[index] : null;

	public static int Index( string path )
	{
		for ( var i = 0; i < Count; i++ )
			if ( string.Equals( paths[i], path, StringComparison.OrdinalIgnoreCase ) ) return i;
		return -1;
	}

	public static bool Mounted( string path ) => CircuitSoundEmitter.Allowed( path ) &&
		(FileSystem.Mounted.FileExists( path + "_c" ) || FileSystem.Mounted.FileExists( path ));
}

/// <summary>
/// Display: plays its sound from where it is each time Play turns on, and stops it when Play
/// turns off. Wired Volume (0–1) and Pitch (0.5–2) override settings, including a silent zero.
/// The host plays at most the policy's SoundsPerSecond per emitter and SoundsPerPlayerPerSecond for
/// all of its owner's emitters together. Play is also a Sandbox signal input.
/// </summary>
[Title( "#circuit.component.sound_emitter" ), Icon( "volume_up" )]
public sealed class CircuitSoundEmitter : CircuitComponent
{
	/// <summary>
	/// The longest sound path accepted.
	/// </summary>
	public const int MaxPathLength = 256;

	string sound = CircuitSounds.Path( 0 );
	float volume = 1;
	float pitch = 1;
	bool wasPlay;
	bool started;
	bool loop;
	static readonly CircuitSoundLoopBudget loops = new();
	bool reserved;
	Guid loopOwner;

	void ReleaseSlot()
	{
		if ( !reserved ) return;
		reserved = false;
		loops.Release( loopOwner );
		loopOwner = Guid.Empty;
	}

	// A transferred loop cannot continue under the previous owner's admission.
	// Leave wasPlay high until a new rising edge. Local playback never takes a slot.
	void CheckSession()
	{
		if ( !reserved || !Networking.IsHost ) return;
		if ( loopOwner != (Owner?.Id ?? Guid.Empty) || !loops.Fits( loopOwner, CircuitHost.Limits(), true ) )
			Stop();
	}

	[Property, ClientEditable, Title( "#circuit.setting.loop" )]
	public bool Loop
	{
		get => loop;
		set
		{
			loop = value;
			if ( Networking.IsHost && !loop && LoopActive ) Stop();
		}
	}

	// A loop is one host-authorized session. Late listeners get its current path and
	// mix. Repeating a finished clip locally never sends additional broadcasts.
	[Sync( SyncFlags.FromHost )] public string LoopPath { get; set; } = "";
	public bool LoopActive => !string.IsNullOrEmpty( LoopPath );
	[Sync( SyncFlags.FromHost )] public float LiveVolume { get; set; }
	[Sync( SyncFlags.FromHost )] public float LivePitch { get; set; } = 1;
	double retry;
	string localLoop = "";
	public float Level => IsWired( "Volume" ) ? Math.Clamp( (float)Number( "Volume" ), 0, 1 ) : Volume;
	public float Tone => IsWired( "Pitch" ) ? Math.Clamp( (float)Number( "Pitch" ), 0.5f, 2 ) : Pitch;

	void SettingsChanged()
	{
		if ( started && Networking.IsHost ) UpdateLevels();
	}

	void UpdateLevels()
	{
		LiveVolume = Level;
		LivePitch = Tone;
	}

	protected override void OnUpdate()
	{
		voice.Update( WorldPosition );
		CheckSession();
		if ( localLoop != LoopPath )
		{
			Release();
			localLoop = LoopPath;
		}
		if ( LoopActive && !Audible && Time.NowDouble >= retry && Allowed( LoopPath ) )
		{
			PlayLocal( LoopPath, LiveVolume, LivePitch );
			retry = Time.NowDouble + (Audible ? 0.1 : 1);
		}
		if ( !Audible ) return;
		playing.Position = WorldPosition;
		playing.Volume = LiveVolume;
		playing.Pitch = LivePitch;
	}

	protected override void OnDisabled()
	{
		voice.Stop();
		ReleaseSlot();
		Release();
		if ( Networking.IsHost ) { started = false; wasPlay = false; LoopPath = ""; }
		base.OnDisabled();
	}

	readonly CircuitSpeechPlayer voice = new();
	bool wasSay;
	double nextSpeech;
	string speech = "";
	int speechVoice = 1;
	float speechRate = 1;

	/// <summary>What it says when Say turns on and the Text input is unwired.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.speech_text" )]
	public string Speech
	{
		get => speech;
		set => speech = CircuitSpeechPlan.Clean( value );
	}

	/// <summary>0 low, 1 normal, 2 high.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.speech_voice" ), Range( 0, 2 ), Step( 1 )]
	public int Voice
	{
		get => speechVoice;
		set => speechVoice = Math.Clamp( value, 0, 2 );
	}

	[Property, ClientEditable, Title( "#circuit.setting.speech_rate" ), Range( 0.6f, 1.6f )]
	public float SpeechRate
	{
		get => speechRate;
		set => speechRate = Clean( value, 0.6f, 1.6f, 1 );
	}

	/// <summary>How many lines the host has had it say.</summary>
	public int Spoken { get; set; }

	/// <summary>Clips this machine started for the last line.</summary>
	public int SpeechClips => voice.Clips;
	public bool Speaking => voice.Speaking;

	/// <summary>
	/// Says the line everywhere if this emitter is under its rates. A line at most every two seconds,
	/// within the owner's sound rate. Host only.
	/// </summary>
	public bool Say( double now )
	{
		if ( !Networking.IsHost || !Active || now < nextSpeech ) return false;
		var line = IsWired( "Text" ) ? CircuitSpeechPlan.Clean( Text( "Text" ) ) : Speech;
		if ( line.Length == 0 ) return false;
		var perOwner = CircuitHost.Hooks().Sound;
		if ( CircuitHost.Hooks().Host is null || !perOwner( this, now ) ) return false;
		nextSpeech = now + 2;
		Spoken++;
		SpeakEverywhere( line, Voice, SpeechRate, Level );
		return true;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void SpeakEverywhere( string line, int tone, float speed, float volume )
	{
		if ( !Active ) return;
		// Too far to hear: don't load or start anything.
		var camera = Scene.Camera;
		if ( camera.IsValid() && camera.WorldPosition.Distance( WorldPosition ) > 4000 ) return;
		voice.Speak( line, tone, speed, volume );
	}

	readonly List<double> recent = new();
	SoundHandle playing;
	public bool Audible => playing is not null && playing.IsPlaying;

	/// <summary>
	/// The sound event it plays (a ".sound" path).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.sound_file" )]
	public string Sound
	{
		get => sound;
		set
		{
			if ( !Allowed( value ) || sound == value ) return;
			sound = value;
			if ( !Networking.IsHost || !started ) return;
			CheckSession();
			if ( !started ) return;
			// Never leave the old event playing if the replacement is missing or rate limited.
			Stop();
			if ( wasPlay && Play ) Start( Time.NowDouble );
		}
	}

	/// <summary>
	/// How loud it plays while the Volume input is unwired (0–1).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.volume" ), Range( 0, 1 )]
	public float Volume
	{
		get => volume;
		set { volume = Clean( value, 0, 1, 1 ); SettingsChanged(); }
	}

	/// <summary>
	/// Its pitch while the Pitch input is unwired (0.5–2).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.pitch" ), Range( 0.5f, 2 )]
	public float Pitch
	{
		get => pitch;
		set { pitch = Clean( value, 0.5f, 2, 1 ); SettingsChanged(); }
	}

	/// <summary>
	/// How many times the host has started its sound.
	/// </summary>
	public int Played { get; set; }

	/// <summary>
	/// How many stops this emitter has broadcast (host only). A stop is sent only after a start that
	/// went out, so toggling Play while the sound rate refuses starts sends nothing.
	/// </summary>
	public int Stopped { get; set; }

	/// <summary>
	/// Plays when it turns on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Play { get => Bool( "Play" ); set => Receive( "Play", value ); }

	/// <summary>
	/// Whether <paramref name="path"/> is a sound event path it may play: a short ".sound" path
	/// that stays inside the game's files.
	/// </summary>
	public static bool Allowed( string path )
	{
		return !string.IsNullOrWhiteSpace( path ) && path.Length <= MaxPathLength
			&& path.EndsWith( ".sound", StringComparison.OrdinalIgnoreCase ) && !path.Contains( ".." ) && !path.Contains( ':' );
	}

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Play", CircuitType.Bool );
		ports.Input( "Volume", CircuitType.Number );
		ports.Input( "Pitch", CircuitType.Number );
		ports.Input( "Say", CircuitType.Bool );
		ports.Input( "Text", CircuitType.String );
	}

	protected override void Evaluate()
	{
		CheckSession();
		var play = Bool( "Play" );
		if ( play && !wasPlay ) Start( Time.NowDouble );
		else if ( !play && wasPlay ) Stop();
		wasPlay = play;
		var say = Bool( "Say" );
		if ( say && !wasSay ) Say( Time.NowDouble );
		wasSay = say;
		if ( started ) UpdateLevels();
	}

	/// <summary>
	/// Starts the sound everywhere if this emitter is under its rate at <paramref name="now"/>.
	/// Returns whether it played. Host only.
	/// </summary>
	public bool Start( double now )
	{
		if ( !Networking.IsHost || !Active ) return false;

		CheckSession();
		if ( reserved || !CircuitSounds.Mounted( Sound ) ) return false;
		var limits = CircuitHost.Limits();
		var owner = Loop ? Owner?.Id ?? Guid.Empty : Guid.Empty;
		if ( Loop && !loops.Fits( owner, limits, false ) ) return false;

		recent.RemoveAll( t => now - t >= 1 || t > now );
		if ( recent.Count >= limits.SoundsPerSecond ) return false;

		var perOwner = CircuitHost.Hooks().Sound;
		if ( CircuitHost.Hooks().Host is null || !perOwner( this, now ) ) return false;

		// Only commit a slot after both start-rate checks have succeeded.
		if ( Loop )
		{
			loops.Take( owner );
			loopOwner = owner;
			reserved = true;
		}
		recent.Add( now );
		Played++;
		started = true;

		UpdateLevels();
		// Only an admitted start publishes the new event to listeners.
		LoopPath = Loop ? Sound : "";
		if ( !Loop ) PlayEverywhere( Sound, LiveVolume, LivePitch );
		return true;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void PlayEverywhere( string path, float level, float tone )
	{
		if ( !Active || !Allowed( path ) ) return;
		Release();
		PlayLocal( path, level, tone );
	}

	void PlayLocal( string path, float level, float tone )
	{
		playing?.Stop();
		playing = CircuitSounds.Mounted( path ) ? global::Sandbox.Sound.Play( path, WorldPosition ) : null;
		if ( playing is null ) return;

		playing.SpacialBlend = 1;
		playing.Volume = Math.Clamp( level, 0, 1 );
		playing.Pitch = Math.Clamp( tone, 0.5f, 2 );
	}

	/// <summary>
	/// Stops the sound everywhere, if a start went out since the last stop. Host only.
	/// </summary>
	public void Stop()
	{
		if ( !Networking.IsHost || !started ) return;

		ReleaseSlot();
		started = false;
		LoopPath = "";
		Stopped++;
		StopEverywhere();
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void StopEverywhere()
	{
		Release();
	}

	void Release()
	{
		playing?.Stop();
		playing = null;
		localLoop = "";
		retry = 0;
	}

	protected override void OnDestroy()
	{
		voice.Stop();
		ReleaseSlot();
		Release();
		base.OnDestroy();
	}
}
