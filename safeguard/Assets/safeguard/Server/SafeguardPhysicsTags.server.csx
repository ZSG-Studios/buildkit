/// <summary>Host tag access uses the same configuration as the predicted collision rules.</summary>
public static class SafeguardPhysicsTags
{
	public static bool IsPlayer( GameObject root ) => root.Tags.Has( "player" ) || root.Tags.Has( SafeguardGhostSettings.Current().Player );
	public static string GhostTag() => SafeguardGhostSettings.Current().Ghost;
	public static string PickupTag() => SafeguardGhostSettings.Current().Pickup;
	public static string FixtureTag() => SafeguardGhostSettings.Current().Fixture;
	public static string VehicleGhostTag() => SafeguardGhostSettings.Current().FixturePass;
	public static void SetTag( GameObject go, string tag, bool on )
	{
		if ( on ) go.Tags.Add( tag );
		else go.Tags.Remove( tag );
	}
}
