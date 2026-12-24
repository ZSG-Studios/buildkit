using System;
using Buildkit.Circuit.Voice;
using Sandbox;
using Sandbox.UI;

namespace Buildkit.Extender;

/// <summary>
/// Installs Circuit's compiled voice adapter once in each scene, with a screen of its own for the permission
/// prompt. The adapter's source is circuit/Assets/Code/Voice, linked in as Code/CircuitVoice.
/// </summary>
internal sealed class ExtenderCircuitVoice : GameObjectSystem<ExtenderCircuitVoice>
{
	private bool _installed;
	private bool _toldHow;
	private ExtenderVoiceRoot _root;

	public ExtenderCircuitVoice( Scene scene ) : base( scene )
	{
		Listen( Stage.StartUpdate, 0, TryInstall, "ExtenderCircuitVoice" );
	}

	// As ExtenderSystem: a script calling Dispose must not drop the hook.
	public override void Dispose() { }

	private void TryInstall()
	{
		if ( !HostOptions.VoiceAdapter || _installed || Scene.IsEditor || Scene != Game.ActiveScene ) return;

		// A dedicated server captures nothing but still has to offer the voice parts and accept them.
		if ( Application.IsHeadless )
		{
			_installed = true;
			CircuitVoiceAdapter.Install( Scene, ( _, _, _ ) => -1, _ => { } );
			return;
		}

		if ( HostOptions.VoicePromptPoll is not null || HostOptions.VoicePromptDismiss is not null )
		{
			_installed = true;
			Install( HostPoll, HostDismiss );
			return;
		}

		if ( !_root.IsValid() )
		{
			var go = new GameObject( true, "Voice permission" );
			go.Flags = GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			go.AddComponent<ScreenPanel>().ZIndex = 10000;
			_root = go.AddComponent<ExtenderVoiceRoot>();
		}

		if ( !_root.Panel.IsValid() ) return;

		_root.Panel.Style.Width = Length.Percent( 100 );
		_root.Panel.Style.Height = Length.Percent( 100 );
		_installed = true;

		// Scripts can reach the prompt's panel and press its button, so it asks only after the player has typed the
		// switch, which no script can set.
		var prompt = new VoicePrompt( _root.Panel );
		Install( prompt.Poll, prompt.Dismiss );
	}

	private void Install( Func<Guid, Guid, string, int> poll, Action<Guid> dismiss )
	{
		if ( !CircuitVoiceAdapter.Install( Scene, ( id, device, words ) =>
		{
			if ( ExtenderVoiceSettings.Enabled ) return poll( id, device, words );
			if ( !_toldHow )
			{
				_toldHow = true;
				Sandbox.UI.Notices.AddNotice( "To use voice, open the console and type extender_voice_listen 1", 12f );
			}
			return -1;
		}, dismiss ) )
			Log.Warning( "Circuit's voice adapter did not install." );
	}

	private Guid _asked;
	private RealTimeSince _sinceAsked;

	// A host game's prompt. The fields are read each time, so a hook that is gone refuses. A yes sooner than anyone can
	// have read the question is not taken yet.
	private int HostPoll( Guid id, Guid device, string words )
	{
		if ( HostOptions.VoicePromptPoll is not { } poll || HostOptions.VoicePromptDismiss is null ) return -1;
		if ( _asked != id )
		{
			_asked = id;
			_sinceAsked = 0;
		}

		var answer = poll( id, device, words );
		return answer == 1 && _sinceAsked < 0.35f ? 0 : answer;
	}

	private void HostDismiss( Guid id ) => HostOptions.VoicePromptDismiss?.Invoke( id );
}

internal sealed class ExtenderVoiceRoot : PanelComponent
{
}
