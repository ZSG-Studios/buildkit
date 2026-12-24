/// <summary>A host that answers one question itself and passes the rest to the real one.</summary>
public sealed class CircuitHostStand : CircuitHostApi
{
	public System.Func<CircuitComponent, Connection, bool> PressRule;
	public System.Func<CircuitComponent, bool> QueryRule;

	public override bool Press( CircuitComponent button, Connection caller )
		=> PressRule is null ? Next.Press( button, caller ) : PressRule( button, caller );
	public override bool Query( CircuitComponent component )
		=> QueryRule is null ? Next.Query( component ) : QueryRule( component );
}

public sealed class CircuitDoorHostStand : CircuitDoorHostApi
{
	public System.Func<GameObject, Connection, string, bool> AllowedRule;
	public System.Func<GameObject, Connection, string, bool> ActRule;
	public System.Func<GameObject, bool> DetachRule;

	public override bool Allowed( GameObject root, Connection caller, string action )
		=> AllowedRule is null ? Next.Allowed( root, caller, action ) : AllowedRule( root, caller, action );
	public override bool Act( GameObject root, Connection caller, string action )
		=> ActRule is null ? Next.Act( root, caller, action ) : ActRule( root, caller, action );
	public override bool Detach( GameObject root )
		=> DetachRule is null ? Next.Detach( root ) : DetachRule( root );
}

public sealed class CircuitVoiceStand : CircuitVoiceApi
{
	public System.Action<CircuitComponent, string> RequestRule;
	public System.Action<CircuitComponent> ForgetRule;

	public override void Request( CircuitComponent device, string op )
	{
		if ( RequestRule is null ) Next?.Request( device, op );
		else RequestRule( device, op );
	}
	public override void Forget( CircuitComponent device )
	{
		if ( ForgetRule is null ) Next?.Forget( device );
		else ForgetRule( device );
	}
}

public sealed class CircuitVoiceClientStand : CircuitVoiceClientLink
{
	public System.Action<CircuitVoiceMessage> ReceiveRule;
	public override void Receive( CircuitVoiceMessage message ) => ReceiveRule( message );
}
