using System.Collections.Generic;
using System.Linq;
using Sandbox;
using Sandbox.Audio;

namespace Buildkit.Extender;

/// <summary>
/// Mixers an addon owns, and the meter readings scripts cannot reach. Everything else is the engine's and scripts use
/// it directly: <see cref="Mixer"/>, <c>LowPassProcessor</c>, <c>HighPassProcessor</c>, <c>DelayProcessor</c>,
/// <c>PitchProcessor</c>, <c>new DspProcessor( "preset" )</c> and <c>SoundHandle.TargetMixer</c>.
/// Local to this machine.
/// </summary>
public static class Mixers
{
	public const int MaxPerAddon = 8;
	public const int MaxTotal = 32;

	// The mixers addons own.
	internal static readonly MixerBook Book = new();

	/// <summary>
	/// A mixer of this addon's own under the game mixer, so the player's game volume still applies. The same name
	/// again returns the same mixer. It is removed, and its sounds stopped, by <see cref="Off"/> and when the scene
	/// changes. Null when refused: too many mixers, the name is taken, or there is no sound here.
	/// </summary>
	public static Mixer Create( string addon, string name )
	{
		ExtenderIds.RequireAddon( addon );
		ExtenderIds.RequireAddon( name );
		return Book.Create( addon, $"{addon}.{name}" );
	}

	/// <summary>Remove every mixer this addon made here.</summary>
	public static void Off( string addon )
	{
		ExtenderIds.RequireAddon( addon );
		Book.RemoveAddon( addon );
	}

	/// <summary>How loud a mixer's output was a moment ago, from 0. It can only be read.</summary>
	public static float Level( Mixer mixer ) => mixer is null ? 0f : mixer.Meter.Current.MaxLevel;

	/// <summary>How many sounds a mixer was playing a moment ago.</summary>
	public static int Voices( Mixer mixer ) => mixer is null ? 0 : mixer.Meter.Current.VoiceCount;
}

internal sealed class MixerBook
{
	private sealed class Entry
	{
		public string Addon;
		public string Name;
		public Mixer Mixer;
		public Scene Scene;
	}

	private readonly List<Entry> _entries = new();

	internal Mixer Create( string addon, string name )
	{
		// A script can destroy a mixer itself, and the engine can rebuild all of them.
		_entries.RemoveAll( x => Mixer.FindMixerByName( x.Name ) != x.Mixer );

		var mine = _entries.FirstOrDefault( x => x.Name == name );
		if ( mine is not null ) return mine.Mixer;
		if ( !HostOptions.Mixers ) return null;

		// The engine picks a sound's mixer by name, so two with one name would play it twice.
		if ( Mixer.FindMixerByName( name ) is not null ) return null;
		if ( _entries.Count >= Mixers.MaxTotal || _entries.Count( x => x.Addon == addon ) >= Mixers.MaxPerAddon ) return null;

		var parent = Mixer.FindMixerByName( "Game" );
		if ( parent is null ) return null;

		var mixer = parent.AddChild();
		mixer.Name = name;
		_entries.Add( new Entry { Addon = addon, Name = name, Mixer = mixer, Scene = Game.ActiveScene } );
		return mixer;
	}

	private void Remove( System.Func<Entry, bool> which )
	{
		foreach ( var entry in _entries.Where( which ).ToArray() )
		{
			_entries.Remove( entry );
			entry.Mixer.StopAll( 0.1f );
			entry.Mixer.ClearProcessors();
			entry.Mixer.Destroy();
		}
	}

	internal void RemoveAddon( string addon ) => Remove( x => x.Addon == addon );

	internal void RemoveScene( Scene scene ) => Remove( x => x.Scene == scene );
}

/// <summary>Removes addon mixers when their scene goes or another map loads into it.</summary>
internal sealed class ExtenderMixerSystem : GameObjectSystem<ExtenderMixerSystem>, ISceneLoadingEvents
{
	public ExtenderMixerSystem( Scene scene ) : base( scene ) { }

	// A script can call this. It removes addon mixers, which any addon can already do.
	public override void Dispose()
	{
		Mixers.Book.RemoveScene( Scene );
		base.Dispose();
	}

	void ISceneLoadingEvents.BeforeLoad( Scene scene, SceneLoadOptions options )
	{
		if ( !options.IsAdditive ) Mixers.Book.RemoveScene( scene );
	}
}
