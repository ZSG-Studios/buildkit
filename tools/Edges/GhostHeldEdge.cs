// Single synchronous host invocation. Only the temporary gun receives synthetic grab states.
var scene = Game.ActiveScene;
if ( !Networking.IsHost || !scene.IsValid() || scene.IsDestroyed || scene.Name != "testing_scene" ||
	Connection.Local == null || Connection.All.Count() != 1 ) return "FAIL GhostHeldEdge requires solo Buildkit Play";
GameObject holder = null;
GameObject first = null;
GameObject second = null;
Physgun gun = null;
try
{
	holder = new GameObject( false, "bk_ghost_gun" );
	holder.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
	holder.NetworkMode = NetworkMode.Never;
	gun = holder.AddComponent<Physgun>();
	holder.Enabled = true;
	if ( !gun.IsValid() || !gun.Active ) return "FAIL temporary physgun inactive";

	first = new GameObject( true, "bk_ghost_first" );
	second = new GameObject( true, "bk_ghost_second" );
	first.WorldPosition = new Vector3( 3000, 1000, 8000 );
	second.WorldPosition = new Vector3( 3100, 1000, 8000 );
	var child = new GameObject( first, true, "bk_ghost_body" );
	child.AddComponent<BoxCollider>();
	var a = child.AddComponent<Rigidbody>();
	second.AddComponent<BoxCollider>();
	var b = second.AddComponent<Rigidbody>();
	var left = first.AddComponent<SafeguardPropSafety>();
	var right = second.AddComponent<SafeguardPropSafety>();
	var tracked = new List<SafeguardPropSafety> { left, right };
	var ghosting = new SafeguardGhosting();
	var fixtures = new SafeguardFixtures();
	var rules = new SafeguardPhysicsRules { Ghosting = false, AntiPush = false, AntiSurf = false, AntiClimb = false };
	var cases = 0;
	for ( int i = 0; i < 8; i++ )
	{
		// Grab, pull, passive hover, hover pull, simultaneous, invalid bodies, same root, release.
		gun._state = new Physgun.GrabState {
			Active = i == 0 || i == 4 || i == 5 || i == 6, Pulling = i == 1, Body = i == 5 ? null : a };
		gun._stateHovered = new Physgun.GrabState {
			Active = i == 2, Pulling = i >= 3 && i <= 6, Body = i == 5 ? null : i == 6 ? a : b };
		var expectedA = i == 0 || i == 1 || i == 4 || i == 6;
		var expectedB = i == 3 || i == 4;
		if ( gun.IsGrabbing( first ) != expectedA || gun.IsGrabbing( second ) != expectedB )
			return $"FAIL stock grab setup case={i} first={gun.IsGrabbing( first )} second={gun.IsGrabbing( second )}";
		ghosting.Collect( scene, tracked, fixtures, rules );
		ghosting.Evaluate( left, rules );
		ghosting.Evaluate( right, rules );
		if ( left.HeldBySync != expectedA || right.HeldBySync != expectedB )
			return $"FAIL held roots case={i} first={left.HeldBySync} second={right.HeldBySync}";
		cases++;
	}
	return $"PASS attached physgun cases={cases} stock root comparisons={cases * 2} child body, grab, pull, hover, simultaneous, invalid, shared root, release";
}
catch ( Exception e ) { return "FAIL GhostHeldEdge " + e.Message; }
finally
{
	if ( gun.IsValid() )
	{
		gun._state = default( Physgun.GrabState );
		gun._stateHovered = default( Physgun.GrabState );
	}
	if ( holder.IsValid() ) holder.DestroyImmediate();
	if ( first.IsValid() ) first.DestroyImmediate();
	if ( second.IsValid() ) second.DestroyImmediate();
}
