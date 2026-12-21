/// <summary>
/// A component that talks over a wireless channel instead of (or as well as) wires: radios and
/// numpad keys. It names its channel in <see cref="ChannelName"/>; on the host it joins that
/// channel when enabled, follows it when the name changes (a new channel number, a new owner),
/// sends with <see cref="Transmit"/> and hears others in <see cref="CircuitComponent.Hear"/>.
/// </summary>
[Hide]
public class CircuitChannelComponent : CircuitComponent
{
	string joined;

	/// <summary>
	/// The channel this component is on now (host only), or null.
	/// </summary>
	public string Joined => joined;

	/// <summary>
	/// Thinks every tick to follow its channel's name.
	/// </summary>
	public override bool Thinks => true;

	/// <summary>
	/// The full channel name this component should be on, scope included, or null for none.
	/// </summary>
	protected virtual string ChannelName() => null;

	/// <summary>
	/// The scope part of a channel name: everyone's when <paramref name="shared"/>, else the
	/// owner's, so players only hear their own components unless they choose otherwise.
	/// </summary>
	protected static string Scope( Connection owner, bool shared ) => shared ? "*" : owner?.Id.ToString() ?? "-";

	/// <summary>
	/// Joins its channel again from scratch (after the host held it inert, it left every channel). Host only.
	/// </summary>
	public void Rejoin()
	{
		joined = null;
		Tune();
	}

	/// <summary>
	/// Joins (or moves to) the channel <see cref="ChannelName"/> names. Host only.
	/// </summary>
	public void Tune()
	{
		if ( !Networking.IsHost ) return;

		var name = ChannelName();
		if ( name == joined ) return;

		joined = name;
		Retuned();
		if ( name is null ) CircuitHost.Hooks().Leave?.Invoke( this );
		else CircuitHost.Hooks().Join?.Invoke( this, name );
	}

	/// <summary>
	/// Runs on the host when the component moves to another channel (or off one), before it joins
	/// the new one: forget what the old channel said.
	/// </summary>
	protected virtual void Retuned() { }

	/// <summary>
	/// Sends <paramref name="value"/> in <paramref name="slot"/> to the others on this component's channel.
	/// </summary>
	protected void Transmit( string slot, CircuitValue value )
	{
		Tune();
		if ( joined is null ) return;

		CircuitHost.Hooks().Send?.Invoke( this, new CircuitMessage { Channel = joined, Slot = slot, Value = value } );
	}

	protected override void Think( float delta ) => Tune();

	protected override void OnEnabled()
	{
		base.OnEnabled();
		if ( Active ) Tune();
	}

	protected override void OnDisabled()
	{
		// The host's Detach takes it off the bus; rejoin when enabled again.
		joined = null;
		base.OnDisabled();
	}
}
