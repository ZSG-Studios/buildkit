using System.Linq;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>
/// Implemented by a script component that wants damage, which it cannot get from the engine itself: put a
/// <see cref="ScriptDamageable"/> on the same object.
/// </summary>
public interface IScriptDamageable
{
	void OnScriptDamage( DamageInfo damage );
}

/// <summary>Takes damage for the <see cref="IScriptDamageable"/> components on its object. Host only.</summary>
public sealed class ScriptDamageable : Component, Component.IDamageable
{
	public void OnDamage( in DamageInfo damage )
	{
		if ( !Networking.IsHost ) return;

		foreach ( var sink in GameObject.Components.GetAll<IScriptDamageable>( FindMode.EnabledInSelf ).ToArray() )
			sink.OnScriptDamage( damage );
	}
}
