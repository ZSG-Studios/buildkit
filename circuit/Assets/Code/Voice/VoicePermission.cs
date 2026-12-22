using System;
using Sandbox;

namespace Buildkit.Circuit.Voice;

/// <summary>One local prompt at a time. Only game code can supply the decision.</summary>
internal sealed class VoicePermission
{
	readonly Func<Guid, Guid, string, int> poll;
	readonly Action<Guid> dismiss;
	Guid ticket;
	Guid device;
	string grammar;
	double expiry;
	bool granted;

	internal VoicePermission( Func<Guid, Guid, string, int> poll, Action<Guid> dismiss )
	{
		this.poll = poll;
		this.dismiss = dismiss;
	}

	internal int Ask( Guid id, Guid target, string commands )
	{
		if ( id == Guid.Empty || target == Guid.Empty || commands is null ) return -1;
		if ( ticket == Guid.Empty )
		{
			if ( commands.Length != 0 && VoiceChoice.Parse( commands ) is null ) return -1;
			ticket = id;
			device = target;
			grammar = commands;
			expiry = RealTime.NowDouble + 10;
		}
		if ( ticket != id ) return -1;
		if ( device != target || grammar != commands || RealTime.NowDouble >= expiry )
		{
			Cancel( id );
			return -1;
		}
		if ( granted ) return 1;
		int decision;
		try { decision = poll( id, target, commands ); }
		catch ( Exception ) { decision = -1; }
		if ( ticket != id ) return -1;
		if ( decision == 0 ) return 0;
		if ( decision != 1 || RealTime.NowDouble >= expiry )
		{
			Cancel( id );
			return -1;
		}
		granted = true;
		expiry = RealTime.NowDouble + 2;
		return 1;
	}

	internal bool Consume( Guid id, string commands )
	{
		if ( ticket != id || !granted ) return false;
		bool accepted = grammar == commands && RealTime.NowDouble < expiry;
		Cancel( id );
		return accepted;
	}

	internal void Tick( bool available )
	{
		if ( !available || RealTime.NowDouble >= expiry ) Cancel( ticket );
	}

	internal void Cancel( Guid id )
	{
		if ( ticket == Guid.Empty || ticket != id ) return;
		ticket = device = Guid.Empty;
		grammar = null;
		granted = false;
		try { dismiss( id ); }
		catch ( Exception ) { }
	}
}
