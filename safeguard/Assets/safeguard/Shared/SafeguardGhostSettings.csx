/// <summary>Set once during script startup on each peer, before applying the first collision rules.</summary>
public sealed class SafeguardGhostSettings
{
	static readonly SafeguardGhostSettings settings = new();
	bool locked;
	public string Ghost { get; private set; } = "safeguard_ghost";
	public string Pickup { get; private set; } = "safeguard_pickup";
	public string Fixture { get; private set; } = "safeguard_fixture";
	public string FixturePass { get; private set; } = "safeguard_fixture_pass";
	public string Player { get; private set; } = "player";
	public string Controller { get; private set; } = "playercontroller";
	public bool CollisionEnabled { get; private set; } = true;
	public float Opacity { get; private set; } = 0.45f;

	public static SafeguardGhostSettings Current()
	{
		settings.locked = true;
		return settings;
	}

	public static bool Configure( string ghost, string pickup, string fixture, string fixturePass,
		string player, string controller, bool collisionEnabled, float opacity )
	{
		if ( settings.locked || !float.IsFinite( opacity ) || opacity < 0 || opacity > 1 ) return false;
		var seen = new HashSet<string>();
		foreach ( var tag in new[] { ghost, pickup, fixture, fixturePass, player, controller } )
		{
			if ( string.IsNullOrWhiteSpace( tag ) || tag == "solid" || tag == "world" || !seen.Add( tag ) ) return false;
			foreach ( var c in tag )
				if ( !(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '_' ) return false;
		}
		settings.Ghost = ghost;
		settings.Pickup = pickup;
		settings.Fixture = fixture;
		settings.FixturePass = fixturePass;
		settings.Player = player;
		settings.Controller = controller;
		settings.CollisionEnabled = collisionEnabled;
		settings.Opacity = opacity;
		settings.locked = true;
		return true;
	}
}
