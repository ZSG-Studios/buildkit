// Exercise the production visual helpers without registering a live feed or changing capture state.
var scene = Game.ActiveScene;
if ( !Game.IsPlaying || !Networking.IsHost || Connection.Local is null || Connection.All.Count() != 1 ||
	!scene.IsValid() || scene.Name != "testing_scene" ) return "FAIL LensEdge requires solo testing_scene";
GameObject mount = null, visual = null, replacement = null;
try
{
	var body = CircuitLooks.Model( "circuit/field/cctv.vmdl" );
	var optic = CircuitLooks.Model( "circuit/field/cctv_lens.vmdl" );
	if ( body is null || body.IsError || optic is null || optic.IsError ) return "FAIL missing camera models";
	mount = new GameObject( true, "bk_lens_edge_mount" );
	visual = new GameObject( true, "bk_lens_edge_visual" );
	var renderer = mount.AddComponent<ModelRenderer>();
	renderer.Model = body;
	var glass = visual.AddComponent<ModelRenderer>();
	glass.Model = optic;
	if ( CircuitFeedCamera.ResolveRenderer( mount, null ) != renderer ||
		CircuitFeedCamera.ResolveRenderer( visual, renderer ) != glass ) return "FAIL initial renderer resolution";
	mount.WorldPosition = new Vector3( 64, 32, 1024 );
	var writes = 0;
	var skips = 0;
	var aim = Rotation.Identity;
	for ( var i = 0; i < 6; ++i )
	{
		if ( i == 1 ) mount.WorldPosition += Vector3.Up * 5f;
		if ( i == 2 ) mount.WorldRotation = Rotation.FromYaw( 90f );
		if ( i == 3 ) mount.WorldScale = new Vector3( 2f, 3f, 0.5f );
		if ( i == 4 ) aim = Rotation.FromYaw( 45f );
		if ( i == 5 ) visual.WorldPosition += Vector3.Up;
		var pose = mount.WorldTransform;
		if ( !CircuitFeedCamera.PositionLens( visual, pose, aim ) ) return $"FAIL movement suppressed {i}";
		writes++;
		if ( (visual.WorldPosition - pose.PointToWorld( new Vector3( 2.4f, 0, 0 ) )).Length > 0.001f ||
			visual.WorldRotation.Distance( aim ) > 0.01f || visual.WorldScale != pose.Scale )
			return $"FAIL incorrect pose {i}";
		for ( var j = 0; j < 64; j++ )
		{
			if ( CircuitFeedCamera.PositionLens( visual, pose, aim ) ||
				CircuitFeedCamera.ResolveRenderer( mount, renderer ) != renderer ||
				CircuitFeedCamera.ResolveRenderer( visual, glass ) != glass ) return $"FAIL stationary {i}/{j}";
			skips++;
		}
	}
	replacement = new GameObject( true, "bk_lens_edge_replacement" );
	var next = replacement.AddComponent<ModelRenderer>();
	next.Model = body;
	mount.DestroyImmediate();
	if ( CircuitFeedCamera.ResolveRenderer( mount, renderer ) is not null ||
		CircuitFeedCamera.ResolveRenderer( replacement, renderer ) != next ) return "FAIL stale renderer retained";
	return $"PASS writes={writes} stationary={skips} cachedLookups={2 * skips} staleRenderer=replaced";
}
catch ( Exception error ) { return "FAIL LensEdge " + error.Message; }
finally
{
	if ( visual.IsValid() ) visual.DestroyImmediate();
	if ( mount.IsValid() ) mount.DestroyImmediate();
	if ( replacement.IsValid() ) replacement.DestroyImmediate();
}
