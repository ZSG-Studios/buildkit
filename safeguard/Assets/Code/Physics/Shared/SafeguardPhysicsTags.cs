namespace Buildkit.Safeguard;

/// <summary>Immutable startup settings for compiled hosts and predicted clients.</summary>
public sealed record SafeguardPhysicsTags
{
	public string Ghost { get; init; } = "safeguard_ghost";
	public string Pickup { get; init; } = "safeguard_pickup";
	public string Fixture { get; init; } = "safeguard_fixture";
	public string FixturePass { get; init; } = "safeguard_fixture_pass";
	public string Player { get; init; } = "player";
	public string Controller { get; init; } = "playercontroller";
	public bool CollisionEnabled { get; init; } = true;
	public float Opacity { get; init; } = 0.45f;

	internal bool Valid()
	{
		if ( !float.IsFinite( Opacity ) || Opacity is < 0 or > 1 ) return false;
		var seen = new System.Collections.Generic.HashSet<string>();
		foreach ( var tag in new[] { Ghost, Pickup, Fixture, FixturePass, Player, Controller } )
		{
			if ( string.IsNullOrWhiteSpace( tag ) || tag is "solid" or "world" || !seen.Add( tag ) ) return false;
			foreach ( var c in tag )
				if ( !(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '_' ) return false;
		}
		return true;
	}
}
