using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;
using Sandbox.Audio;
using Sandbox.UI;

namespace Buildkit.Extender;

/// <summary>
/// The parts of the engine's web and media classes that scripts cannot reach on their own: its MusicPlayer, and the
/// controls of a WebPanel's surface. WebPanel and VideoPlayer themselves scripts already have; ask
/// <see cref="Refusal"/> before giving them an address. See Docs/Media.md.
/// </summary>
public static class Media
{
	/// <summary>Streams open at once on one machine, so that a mistake in a loop stops here.</summary>
	public const int MaxOpen = 16;

	/// <summary>Each player's own off switch for web content. Off closes what <see cref="Audio"/> opened.</summary>
	[ConVar( "extender_media", ConVarFlags.Saved | ConVarFlags.Protected )]
	internal static bool Enabled { get; set; } = true;

	/// <summary>
	/// Why this machine should not load an address for an addon, or null when it may: the server owner's list (see
	/// <see cref="Web"/>) and this player's off switch. The site sees the player's IP address.
	/// </summary>
	public static string Refusal( string addon, string url )
	{
		ExtenderIds.RequireAddon( addon );

		if ( !Enabled ) return "This player has turned web content off (extender_media).";
		if ( Application.IsDedicatedServer || !Game.ActiveScene.IsValid() || Game.ActiveScene.IsEditor ) return "Nothing can play here.";

		if ( Web.MediaRefusal( addon, url ) is { } refusal ) return refusal;

		// The engine's own address rules. This looks the name up, so the check while playing leaves it out.
		return Http.IsAllowed( new Uri( url ) ) ? null : "The engine does not allow that address.";
	}

	/// <summary>
	/// Streamed audio such as a radio station, through the engine's MusicPlayer, on this machine. Call from a
	/// Shared script for every player to hear it. Null when refused. Dispose it to end it.
	/// </summary>
	public static StreamedAudio Audio( string addon, string url )
	{
		var refusal = Refusal( addon, url );
		var open = refusal is null ? Game.ActiveScene.GetSystem<ExtenderMediaSystem>().Open : null;
		if ( open?.Count >= MaxOpen ) refusal = $"{MaxOpen} streams are open already. Dispose one first.";

		if ( refusal is not null )
		{
			// The owner may never see what the addon does with a refusal.
			if ( ServiceGuard.Limits.Take( "refused", addon, 3, 10 ) ) ServiceGuard.Info( "[Extender] " + refusal );
			return null;
		}

		StreamedAudio audio;

		try
		{
			audio = new StreamedAudio( MusicPlayer.PlayUrl( new Uri( url ).AbsoluteUri ), addon, url );
		}
		catch ( Exception e )
		{
			ServiceGuard.Info( $"[Extender] '{addon}' could not play {url}: {e.Message}" );
			return null;
		}

		open.Add( audio );
		return audio;
	}

	/// <summary>The controls of a panel's web surface. Null when the panel is gone.</summary>
	public static WebControls Controls( WebPanel page ) => page.IsValid() ? new WebControls( page ) : null;

	/// <summary>Close an addon's streams on this machine. <see cref="Addons.Release"/> calls it.</summary>
	public static void Off( string addon )
	{
		ExtenderIds.RequireAddon( addon );
		if ( !Game.ActiveScene.IsValid() ) return;

		Game.ActiveScene.GetSystem<ExtenderMediaSystem>().Close( x => x.Addon == addon );
	}
}

/// <summary>A stream from <see cref="Media.Audio"/>: the engine's MusicPlayer.</summary>
public sealed class StreamedAudio : IDisposable
{
	private MusicPlayer _player;
	private bool _paused;

	private readonly string _addon;
	private readonly string _url;

	internal StreamedAudio( MusicPlayer player, string addon, string url )
	{
		_player = player;
		_addon = addon;
		_url = url;
	}

	internal string Addon => _addon;
	internal string Url => _url;

	/// <summary>False once disposed: by you, by <see cref="Media.Off"/>, a map change, or the owner or player.</summary>
	public bool IsOpen => _player is not null;

	public Action OnFinished
	{
		get => _player?.OnFinished;
		set { if ( _player is not null ) _player.OnFinished = value; }
	}

	public Action OnRepeated
	{
		get => _player?.OnRepeated;
		set { if ( _player is not null ) _player.OnRepeated = value; }
	}

	public Vector3 Position
	{
		get => _player?.Position ?? default;
		set { if ( _player is not null ) _player.Position = value; }
	}

	/// <summary>True plays it in the player's ears instead of at Position.</summary>
	public bool ListenLocal
	{
		get => _player?.ListenLocal ?? false;
		set { if ( _player is not null ) _player.ListenLocal = value; }
	}

	public float Volume
	{
		get => _player?.Volume ?? 0;
		set { if ( _player is not null ) _player.Volume = value; }
	}

	/// <summary>How far it carries.</summary>
	public float Distance
	{
		get => _player?.Distance ?? 0;
		set { if ( _player is not null ) _player.Distance = value; }
	}

	public Curve Falloff
	{
		get => _player?.Falloff ?? default;
		set { if ( _player is not null ) _player.Falloff = value; }
	}

	public Mixer TargetMixer
	{
		get => _player?.TargetMixer;
		set { if ( _player is not null ) _player.TargetMixer = value; }
	}

	public bool LipSync
	{
		get => _player?.LipSync ?? false;
		set { if ( _player is not null ) _player.LipSync = value; }
	}

	public IReadOnlyList<float> Visemes => _player?.Visemes ?? Array.Empty<float>();

	public bool Paused
	{
		get => _paused;
		set { if ( _player is not null && value != _paused ) _player.Paused = _paused = value; }
	}

	public bool Repeat
	{
		get => _player?.Repeat ?? false;
		set { if ( _player is not null ) _player.Repeat = value; }
	}

	/// <summary>0 for a live stream.</summary>
	public float Duration => _player?.Duration ?? 0;
	public float PlaybackTime => _player?.PlaybackTime ?? 0;
	public int SampleRate => _player?.SampleRate ?? 0;
	public int Channels => _player?.Channels ?? 0;

	/// <summary>The station or track name, when the stream says.</summary>
	public string Title => _player?.Title;

	public float Amplitude => _player?.Amplitude ?? 0;
	public float[] Spectrum => _player is null ? Array.Empty<float>() : _player.Spectrum.ToArray();

	public void Seek( float seconds ) => _player?.Seek( seconds );
	public void Stop() => _player?.Stop();

	public void Dispose()
	{
		_player?.Dispose();
		_player = null;
	}
}

/// <summary>What the engine's WebSurface offers beyond its panel. Made by <see cref="Media.Controls"/>.</summary>
public sealed class WebControls
{
	private readonly WebPanel _page;

	internal WebControls( WebPanel page ) => _page = page;

	private WebSurface Surface => _page.IsValid() ? _page.Surface : null;

	public string Title => Surface?.PageTitle;

	/// <summary>The cursor the page asks for, such as "pointer" over a link.</summary>
	public string Cursor => Surface?.Cursor;

	/// <summary>Slows a page nobody is looking at. It does not silence it.</summary>
	public bool InBackgroundMode
	{
		get => Surface?.InBackgroundMode ?? false;
		set { if ( Surface is { } surface ) surface.InBackgroundMode = value; }
	}

	public bool KeyFocus
	{
		get => Surface?.HasKeyFocus ?? false;
		set { if ( Surface is { } surface ) surface.HasKeyFocus = value; }
	}

	// Input for a screen the panel's own mouse and keys do not reach. Positions are in the page's pixels.
	public void MouseMove( Vector2 position ) => Surface?.TellMouseMove( position );
	public void MouseButton( MouseButtons button, bool down ) => Surface?.TellMouseButton( button, down );
	public void MouseWheel( int delta ) => Surface?.TellMouseWheel( delta );

	/// <summary>A Windows virtual key code. The engine refuses the clipboard keys.</summary>
	public void Key( uint key, KeyboardModifiers modifiers, bool down ) => Surface?.TellKey( key, modifiers, down );
	public void Character( uint character, KeyboardModifiers modifiers = default ) => Surface?.TellChar( character, modifiers );
}

/// <summary>
/// Keeps the open streams, so that the player's switch, the owner taking a site back, a map change and
/// <see cref="Media.Off"/> can close them.
/// </summary>
internal sealed class ExtenderMediaSystem : GameObjectSystem<ExtenderMediaSystem>
{
	internal readonly List<StreamedAudio> Open = new();

	public ExtenderMediaSystem( Scene scene ) : base( scene )
	{
		Listen( Stage.StartUpdate, 0, Check, "ExtenderMedia" );
	}

	// No base.Dispose: the checks go on afterwards.
	public override void Dispose() => Close( _ => true );

	private void Check()
	{
		if ( Open.Count == 0 ) return;

		Close( x => !x.IsOpen || !Media.Enabled || Web.MediaRefusal( x.Addon, x.Url ) is not null );
	}

	internal void Close( Func<StreamedAudio, bool> which )
	{
		foreach ( var audio in Open.Where( which ).ToArray() )
		{
			Open.Remove( audio );
			audio.Dispose();
		}
	}
}
