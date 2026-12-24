/// <summary>The Remote Notifier's placement and edit settings.</summary>
public sealed class CircuitNotifierDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.notifier_message" )]
	public string Message
	{
		get => Values.Read( "Message" ) is { } node ? Json.FromNode<string>( node ) : "Signal received";
		set => Values.Write( "Message", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.notifier_others" )]
	public bool Others
	{
		get => Values.Read( "Others" ) is { } node ? Json.FromNode<bool>( node ) : false;
		set => Values.Write( "Others", Json.ToNode( value ) );
	}
}
