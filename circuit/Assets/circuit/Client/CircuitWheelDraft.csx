/// <summary>The Wheel's settings before it's placed.</summary>
public sealed class CircuitWheelDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.top_speed" ), Range( 0, 3000 )]
	public float TopSpeed
	{
		get => Values.Read( "TopSpeed" ) is { } node ? Json.FromNode<float>( node ) : 500;
		set => Values.Write( "TopSpeed", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.wheel_torque" ), Range( 0, 1000000 )]
	public float Torque
	{
		get => Values.Read( "Torque" ) is { } node ? Json.FromNode<float>( node ) : 0;
		set => Values.Write( "Torque", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.brake_torque" ), Range( 1, 1000000 )]
	public float BrakeTorque
	{
		get => Values.Read( "BrakeTorque" ) is { } node ? Json.FromNode<float>( node ) : 500000;
		set => Values.Write( "BrakeTorque", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.max_steer" ), Range( 0, 60 )]
	public float MaxSteer
	{
		get => Values.Read( "MaxSteer" ) is { } node ? Json.FromNode<float>( node ) : 30;
		set => Values.Write( "MaxSteer", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.grip" ), Range( 0, 4 )]
	public float Grip
	{
		get => Values.Read( "Grip" ) is { } node ? Json.FromNode<float>( node ) : 1.5f;
		set => Values.Write( "Grip", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.suspension" ), Range( 0, 16 )]
	public float Suspension
	{
		get => Values.Read( "Suspension" ) is { } node ? Json.FromNode<float>( node ) : 4;
		set => Values.Write( "Suspension", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.stiffness" ), Range( 1, 30 )]
	public float Stiffness
	{
		get => Values.Read( "Stiffness" ) is { } node ? Json.FromNode<float>( node ) : 6;
		set => Values.Write( "Stiffness", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.reversed" )]
	public bool Reversed
	{
		get => Values.Read( "Reversed" ) is { } node ? Json.FromNode<bool>( node ) : false;
		set => Values.Write( "Reversed", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn
	{
		get => Values.Read( "ToggleOn" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "ToggleOn", Json.ToNode( value ) );
	}
}
