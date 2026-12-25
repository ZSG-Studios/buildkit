/// <summary>Root classification, rigid body motion and freezing.</summary>
public static class SafeguardBodies
{
	public static bool IsCityRoot( GameObject root ) => root.Tags.Has( "city" ) || root.Tags.Has( "world" )
		|| root.GetComponent<MapInstance>( true ).IsValid() || root.GetComponent<Terrain>( true ).IsValid();

	/// <summary>A Sandbox vehicle with someone in any seat drives on its own rules (it may hit players when allowed).</summary>
	public static bool DrivenVehicle( GameObject root )
	{
		var car = root.Components.Get<FourWheelVehicle>( FindMode.EverythingInSelfAndDescendants );
		if ( !car.IsValid() ) return false;
		// Every chair, not only the driver's: a newer Sandbox adds passenger seats.
		foreach ( var seat in car.Components.GetAll<BaseChair>( FindMode.EverythingInSelfAndDescendants ) )
			if ( seat.IsOccupied ) return true;
		return false;
	}

	public static float Speed( GameObject root )
	{
		var speed = 0f;
		foreach ( var body in root.Components.GetAll<Rigidbody>( FindMode.EnabledInSelfAndDescendants ) )
		{
			if ( body.MotionEnabled ) speed = MathF.Max( speed, body.Velocity.Length );
		}
		return speed;
	}

	/// <summary>Sideways speed only: a prop dropped onto a counter is not pushing it.</summary>
	public static float HorizontalSpeed( GameObject root )
	{
		var speed = 0f;
		foreach ( var body in root.Components.GetAll<Rigidbody>( FindMode.EnabledInSelfAndDescendants ) )
		{
			if ( body.MotionEnabled ) speed = MathF.Max( speed, body.Velocity.WithZ( 0 ).Length );
		}
		return speed;
	}

	public static void Freeze( GameObject root )
	{
		if ( !root.IsValid() ) return;
		foreach ( var body in root.Components.GetAll<Rigidbody>( FindMode.EnabledInSelfAndDescendants ) )
		{
			if ( !body.MotionEnabled ) continue;
			body.Velocity = Vector3.Zero;
			body.AngularVelocity = Vector3.Zero;
			body.MotionEnabled = false;
		}
	}

	/// <summary>Sandbox marks weapons as owned too; a weapon's damage is combat, not a prop.</summary>
	public static bool IsWeapon( GameObject root ) =>
		root.Components.Get<BaseCombatWeapon>( FindMode.EverythingInSelfAndDescendants ) is not null;

	public static bool IsVehicle( GameObject root ) =>
		root is not null && root.Components.Get<FourWheelVehicle>( FindMode.EverythingInSelfAndDescendants ) is not null;
}
