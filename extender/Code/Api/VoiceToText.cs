using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;
using Sandbox.Speech;

namespace Buildkit.Extender;

/// <summary>What was heard after one VoiceToText.Listen.</summary>
public sealed class VoiceResult
{
	internal VoiceResult( bool matched, string text, int index, float confidence )
	{
		Matched = matched;
		Text = text;
		Index = index;
		Confidence = confidence;
	}

	/// <summary>False when nothing was heard, or nothing close enough to one of the phrases.</summary>
	public bool Matched { get; }

	/// <summary>The phrase as you gave it, or what the player said when you gave none. Empty when not matched.</summary>
	public string Text { get; }

	/// <summary>Which of your phrases it was, counted from 0, or -1.</summary>
	public int Index { get; }

	public float Confidence { get; }
}

/// <summary>
/// Turns what the local player says into text, with their Windows speech recognition and default microphone. It
/// works on the player's own machine only and nothing is sent anywhere: send the host just what your addon needs.
/// The player has to allow it first by typing "extender_voice_listen 1", and sees a line on screen while it
/// listens. One thing listens at a time, for a few seconds. What was heard goes to your callback and is not kept.
/// </summary>
public static class VoiceToText
{
	public const int MaxPhrases = 16;
	public const int MaxPhraseLength = 40;
	public const float Seconds = 5f;
	/// <summary>Listens a minute, for one addon and for all of them together.</summary>
	public const int PerMinute = 6;

	internal static readonly VoiceListener Listener = new();

	/// <summary>False on a dedicated server and on a PC with no speech language installed.</summary>
	public static bool Supported => Listener.Supported();

	/// <summary>True when the player has allowed addons to listen.</summary>
	public static bool Allowed => Listener.Allowed();

	/// <summary>True while anything on this PC is listening.</summary>
	public static bool Listening => Listener.Busy();

	/// <summary>
	/// Listens once. With phrases, the answer is one of them or nothing; with null, it is free dictation. False
	/// when it cannot listen now: not supported, not allowed by the player, something else is listening, or too
	/// many calls this minute. Otherwise done is called once, on the main thread, unless the addon is released or
	/// the scene ends first.
	/// </summary>
	public static bool Listen( string addon, IReadOnlyList<string> phrases, Action<VoiceResult> done ) =>
		Listener.Listen( addon, phrases, done );

	/// <summary>Stops the addon's listening without calling done.</summary>
	public static void Cancel( string addon ) => Listener.Cancel( addon );
}

internal static class ExtenderVoiceSettings
{
	/// <summary>
	/// Off until the player turns it on. Protected, and on a static class, so no script can switch it on.
	/// </summary>
	[ConVar( "extender_voice_listen", ConVarFlags.Saved | ConVarFlags.Protected,
		Help = "Lets addons listen to your microphone to turn speech into words. Once set to 1 it stays on, on every server, until you type extender_voice_listen 0." )]
	internal static bool Enabled { get; set; }
}

/// <summary>The one listening request. The engine part is replaceable so it can be tested.</summary>
internal sealed class VoiceListener
{
	internal const float CommandConfidence = 0.7f;

	sealed class Request
	{
		internal string Addon;
		internal string[] Phrases;
		internal Action<VoiceResult> Done;
		internal IValid Scene;
		internal double Ends;

		// Set on the recognizer's thread, read on the main thread.
		internal volatile VoiceResult Heard;
	}

	Request current;

	internal Func<bool> Supported = () => !Application.IsDedicatedServer && !Application.IsHeadless && Recognition.IsSupported;
	internal Func<bool> Allowed = () => ExtenderVoiceSettings.Enabled;
	internal Func<bool> Busy = () => Recognition.IsListening;
	internal Action<Recognition.OnSpeechResult, IEnumerable<string>> Start = Recognition.Start;
	internal Action Stop = Recognition.Stop;
	internal Func<double> Now = () => RealTime.NowDouble;
	internal Func<IValid> CurrentScene = () => Game.ActiveScene;

	internal VoiceListener() { }

	/// <summary>The addon that is listening, or null.</summary>
	internal string Addon => current?.Addon;

	internal bool Listen( string addon, IReadOnlyList<string> phrases, Action<VoiceResult> done )
	{
		ExtenderIds.RequireAddon( addon );
		ArgumentNullException.ThrowIfNull( done );
		var choices = Choices( phrases );

		if ( !HostOptions.VoiceListening || current is not null || !Supported() || !Allowed() || Busy() ) return false;
		if ( !ServiceGuard.Limits.Take( "voice", addon, VoiceToText.PerMinute, VoiceToText.PerMinute ) ) return false;

		var request = new Request { Addon = addon, Phrases = choices, Done = done, Scene = CurrentScene(), Ends = Now() + VoiceToText.Seconds };
		current = request;

		try
		{
			Start( result => request.Heard = Read( request.Phrases, result ), choices );
		}
		catch ( Exception e )
		{
			current = null;
			ExtenderLog.Warn( $"Voice recognition could not start: {e.Message}" );
			return false;
		}

		return true;
	}

	string[] Choices( IReadOnlyList<string> phrases )
	{
		if ( phrases is null ) return null;

		// An empty list would make the engine take free dictation instead.
		if ( phrases.Count is 0 or > VoiceToText.MaxPhrases )
			throw new ArgumentException( $"Give 1 to {VoiceToText.MaxPhrases} phrases, or null for dictation." );

		var choices = new string[phrases.Count];
		for ( int i = 0; i < choices.Length; i++ )
		{
			var phrase = phrases[i]?.Trim();
			if ( string.IsNullOrEmpty( phrase ) || phrase.Length > VoiceToText.MaxPhraseLength
				|| !phrase.All( c => char.IsLetterOrDigit( c ) || c is ' ' or '-' or '\'' ) )
				throw new ArgumentException( $"A phrase is 1 to {VoiceToText.MaxPhraseLength} letters, digits, spaces, '-' or '''." );
			choices[i] = phrase;
		}

		return choices;
	}

	VoiceResult Read( string[] choices, SpeechRecognitionResult result )
	{
		var miss = new VoiceResult( false, "", -1, result.Confidence );
		if ( !result.Success || string.IsNullOrWhiteSpace( result.Text ) ) return miss;
		if ( choices is null ) return new VoiceResult( true, result.Text, -1, result.Confidence );
		if ( result.Confidence < CommandConfidence ) return miss;

		var index = Array.FindIndex( choices, x => string.Equals( x, result.Text, StringComparison.OrdinalIgnoreCase ) );
		return index < 0 ? miss : new VoiceResult( true, choices[index], index, result.Confidence );
	}

	/// <summary>Main thread, once a frame.</summary>
	internal void Tick()
	{
		var request = current;
		if ( request is null ) return;

		if ( request.Scene is null || !request.Scene.IsValid )
		{
			End( request );
			return;
		}

		var heard = request.Heard;
		if ( !Allowed() )
		{
			// The player took the permission back, so what was heard is not passed on.
			heard = new VoiceResult( false, "", -1, 0 );
		}
		else if ( heard is null )
		{
			// The engine stops by itself after a silence, without telling anyone.
			if ( Busy() && Now() < request.Ends ) return;
			heard = new VoiceResult( false, "", -1, 0 );
		}

		End( request );

		try { request.Done( heard ); }
		catch ( Exception e ) { ExtenderLog.Warn( $"Addon '{request.Addon}' failed on a voice result: {e.Message}" ); }
	}

	internal void Cancel( string addon )
	{
		if ( current is not null && current.Addon == addon ) End( current );
	}

	void End( Request request )
	{
		current = null;

		// A result means the engine has already stopped, and something else may be listening by now.
		if ( request.Heard is null && Busy() ) Stop();
	}

	internal void Reset()
	{
		if ( current is not null ) End( current );
	}
}
