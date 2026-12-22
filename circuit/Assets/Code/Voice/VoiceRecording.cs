using Sandbox;
using Sandbox.Audio;

namespace Buildkit.Circuit.Voice;

internal sealed class VoiceRecording
{
	Sandbox.Voice local;
	Mixer mixer;
	MixerHandle previous;
	VoiceTap tap;

	internal bool Valid => local.IsValid() && local.Active && !local.IsProxy &&
		local.Mode == Sandbox.Voice.ActivateMode.PushToTalk && local.Network.Owner == Connection.Local && local.TargetMixer == mixer && local.Loopback;

	internal bool Start( Scene scene )
	{
		if ( Mixer.Voice is null ) return false;
		foreach ( var voice in scene.GetAllComponents<Sandbox.Voice>() )
		{
			if ( !voice.Active || voice.IsProxy || voice.Network.Owner != Connection.Local ) continue;
			// Never reroute a pre-existing loopback or attach to an ambiguous local player.
			if ( local is not null || voice.Loopback || voice.IsRecording ) return false;
			local = voice;
		}
		if ( local is null || local.Mode != Sandbox.Voice.ActivateMode.PushToTalk ) return false;
		previous = local.VoiceMixer;
		mixer = Mixer.Voice.AddChild();
		mixer.Name = "Circuit take " + mixer.Id;
		tap = new VoiceTap();
		mixer.AddProcessor( tap );
		local.TargetMixer = mixer;
		if ( local.TargetMixer != mixer ) return false;
		// Never start, stop, or change the player's ordinary push-to-talk input.
		local.Loopback = true;
		return true;
	}

	internal void Update() => tap.Armed = Valid && local.IsRecording;

	internal byte[] Finish( bool keep )
	{
		if ( mixer is null ) return null;
		var data = tap?.Finish( keep );
		if ( local.IsValid() )
		{
			local.Loopback = false;
			if ( local.VoiceMixer.Id == mixer.Id ) local.VoiceMixer = previous;
		}
		if ( tap is not null ) mixer.RemoveProcessor( tap );
		mixer.Destroy();
		mixer = null;
		return data;
	}
}
