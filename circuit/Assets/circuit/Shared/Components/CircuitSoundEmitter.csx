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
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			loop = value;
			if ( Networking.IsHost && !loop && LoopActive && !IsWired( "Loop" ) ) Stop();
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

	// Speech is gone: a save, dupe or blueprint made before may still hold a wire into Say or Text. It is
	// dropped before anything reads the wires. The old speech settings are ignored by loading itself.
	protected override void OnEnabled()
	{
		if ( Networking.IsHost ) Wires.RemoveAll( w => w is not null &&
			(string.Equals( w.Input, "Say", StringComparison.OrdinalIgnoreCase ) || string.Equals( w.Input, "Text", StringComparison.OrdinalIgnoreCase )) );
		base.OnEnabled();
	}

	protected override void OnDisabled()
	{
		ReleaseSlot();
		Release();
		if ( Networking.IsHost ) { started = false; wasPlay = false; LoopPath = ""; }
		base.OnDisabled();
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
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			if ( !Allowed( value ) || sound == value ) return;
			sound = value;
			if ( !Networking.IsHost || !started ) return;
			CheckSession();
			if ( !started ) return;
			// Never leave the old event playing if the replacement is missing or rate limited.
			Stop();
			if ( wasPlay ) Start( Time.NowDouble );
		}
	}

	/// <summary>
	/// How loud it plays while the Volume input is unwired (0–1).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.volume" ), Range( 0, 1 )]
	public float Volume
	{
		get => volume;
		set { if ( !MayEditSettings( Rpc.Caller ) ) return; volume = Clean( value, 0, 1, 1 ); SettingsChanged(); }
	}

	/// <summary>
	/// Its pitch while the Pitch input is unwired (0.5–2).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.pitch" ), Range( 0.5f, 2 )]
	public float Pitch
	{
		get => pitch;
		set { if ( !MayEditSettings( Rpc.Caller ) ) return; pitch = Clean( value, 0.5f, 2, 1 ); SettingsChanged(); }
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
		// Which of the ten sounds, 1 to 10 in the order the settings list them.
		ports.Setting( "Sound", CircuitType.Number );
		ports.Setting( "Loop", CircuitType.Bool );
		ports.Output( "Active", CircuitType.Bool );
	}

	bool ownToggleOn;
	/// <summary>Whether a press on Play starts it and the next one stops it, instead of holding.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn { get => ownToggleOn; set { if ( MayEditSettings( Rpc.Caller ) ) ownToggleOn = value; } }

	readonly CircuitSwitch power = new();
	string startedPath = "";
	bool startedLoop;

	// The wired choice, else the setting. A number outside the list keeps the setting.
	string Chosen => IsWired( "Sound" ) ? CircuitSounds.Path( (int)Math.Round( Number( "Sound" ) ) - 1 ) ?? Sound : Sound;

	protected override void Evaluate()
	{
		CheckSession();
		var play = power.Read( Bool( "Play" ), ToggleOn );
		if ( play && !wasPlay ) Start( Time.NowDouble );
		else if ( !play && wasPlay ) Stop();
		else if ( play && started && (startedPath != Chosen || startedLoop != SettingBool( "Loop", Loop )) )
		{
			Stop();
			Start( Time.NowDouble );
		}
		wasPlay = play;
		if ( started ) UpdateLevels();
		Set( "Active", started );
	}

	/// <summary>
	/// Starts the sound everywhere if this emitter is under its rate at <paramref name="now"/>.
	/// Returns whether it played. Host only.
	/// </summary>
	public bool Start( double now )
	{
		if ( !Networking.IsHost || !Active ) return false;

		CheckSession();
		var path = Chosen;
		var looping = SettingBool( "Loop", Loop );
		if ( reserved || !CircuitSounds.Mounted( path ) ) return false;
		var limits = CircuitHost.Limits();
		var owner = looping ? Owner?.Id ?? Guid.Empty : Guid.Empty;
		if ( looping && !loops.Fits( owner, limits, false ) ) return false;

		recent.RemoveAll( t => now - t >= 1 || t > now );
		if ( recent.Count >= limits.SoundsPerSecond ) return false;

		var perOwner = CircuitHost.Hooks().Sound;
		if ( CircuitHost.Hooks().Host is null || !perOwner( this, now ) ) return false;

		// Only commit a slot after both start-rate checks have succeeded.
		if ( looping )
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
		startedPath = path;
		startedLoop = looping;
		LoopPath = looping ? path : "";
		Set( "Active", true );
		if ( !looping ) PlayEverywhere( path, LiveVolume, LivePitch );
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
		Set( "Active", false );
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
		ReleaseSlot();
		Release();
		base.OnDestroy();
	}
}
