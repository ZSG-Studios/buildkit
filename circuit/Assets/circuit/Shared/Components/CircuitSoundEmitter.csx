/// <summary>
/// Display: plays its sound from where it is each time Play turns on, and stops it when Play
/// turns off. Volume (0–1) and Pitch (0.5–2) inputs override its settings while above 0.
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

	string sound = "sounds/ui/ui.select.sound";
	float volume = 1;
	float pitch = 1;
	bool wasPlay;
	bool started;
	readonly List<double> recent = new();
	SoundHandle playing;

	/// <summary>
	/// The sound event it plays (a ".sound" path).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.sound_file" )]
	public string Sound
	{
		get => sound;
		set => sound = Allowed( value ) ? value : sound;
	}

	/// <summary>
	/// How loud it plays while the Volume input is 0 (0–1).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.volume" ), Range( 0, 1 )]
	public float Volume
	{
		get => volume;
		set => volume = Clean( value, 0, 1, 1 );
	}

	/// <summary>
	/// Its pitch while the Pitch input is 0 (0.5–2).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.pitch" ), Range( 0.5f, 2 )]
	public float Pitch
	{
		get => pitch;
		set => pitch = Clean( value, 0.5f, 2, 1 );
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
	}

	protected override void Evaluate()
	{
		var play = Bool( "Play" );
		if ( play && !wasPlay ) Start( Time.NowDouble );
		else if ( !play && wasPlay ) Stop();
		wasPlay = play;
	}

	/// <summary>
	/// Starts the sound everywhere if this emitter is under its rate at <paramref name="now"/>.
	/// Returns whether it played. Host only.
	/// </summary>
	public bool Start( double now )
	{
		if ( !Networking.IsHost ) return false;

		recent.RemoveAll( t => now - t >= 1 || t > now );
		if ( recent.Count >= CircuitHost.Limits().SoundsPerSecond ) return false;

		var perOwner = CircuitHost.Hooks().Sound;
		if ( perOwner is null || !perOwner( this, now ) ) return false;

		recent.Add( now );
		Played++;
		started = true;

		var level = Number( "Volume" ) > 0 ? Math.Clamp( (float)Number( "Volume" ), 0, 1 ) : Volume;
		var tone = Number( "Pitch" ) > 0 ? Math.Clamp( (float)Number( "Pitch" ), 0.5f, 2 ) : Pitch;
		PlayEverywhere( Sound, level, tone );
		return true;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void PlayEverywhere( string path, float level, float tone )
	{
		if ( !Allowed( path ) ) return;

		playing?.Stop();
		playing = global::Sandbox.Sound.Play( path, WorldPosition );
		if ( playing is null ) return;

		playing.Volume = Math.Clamp( level, 0, 1 );
		playing.Pitch = Math.Clamp( tone, 0.5f, 2 );
	}

	/// <summary>
	/// Stops the sound everywhere, if a start went out since the last stop. Host only.
	/// </summary>
	public void Stop()
	{
		if ( !Networking.IsHost || !started ) return;

		started = false;
		Stopped++;
		StopEverywhere();
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void StopEverywhere()
	{
		playing?.Stop();
		playing = null;
	}

	protected override void OnDestroy()
	{
		playing?.Stop();
		base.OnDestroy();
	}
}
