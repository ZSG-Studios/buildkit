// One synchronous solo invocation. Runtime weapon input and multi-frame imagery have separate receipts.
var scene = Game.ActiveScene;
var owner = Connection.Local;
if ( !Game.IsEditor || !Game.IsPlaying || !Networking.IsHost || !scene.IsValid() ||
	scene.IsDestroyed || scene.Name != "testing_scene" || owner is null ||
	Connection.All.Count() != 1 || Connection.Find( owner.Id ) != owner || !scene.Camera.IsValid() )
	return "FAIL requires the disposable solo Buildkit testing_scene and an active camera";

var hooks = AccessTabletHooks.State();
if ( hooks.Count == null || hooks.Caption == null || hooks.Picture == null || hooks.Close == null )
	return "FAIL mounted tablet provider is unavailable";

List<GameObject> Lenses() => scene.GetAllObjects( false ).Where( go =>
	go.IsValid() && !go.IsDestroyed && go.Name == "circuit_feed_lens" ).ToList();
if ( Lenses().Count != 0 || scene.GetAllComponents<CircuitFeedCamera>().Any( feed => CircuitFeedViewer.Owned( feed ) ) ||
	scene.GetAllObjects( false ).Any( go => go.IsValid() && !go.IsDestroyed && go.Name == "Access tablet display" ) )
	return "FAIL requires an idle tablet provider and no existing owned feeds";

GameObject holder = null;
GameObject cameraRoot = null;
GameObject opened = null;
AccessTabletView viewer = null;
string result = "FAIL tablet edge did not complete";

string Exercise()
{
	Ownable.Set( cameraRoot, null );
	hooks.Close( viewer );
	if ( hooks.Count() != 0 || CircuitFeedViewer.Owned( cameraRoot.GetComponent<CircuitFeedCamera>() ) )
		return "FAIL unowned fixture was listed";

	var camera = cameraRoot.GetComponent<CircuitFeedCamera>();
	Ownable.Set( cameraRoot, owner );
	camera.RunEvaluate();
	hooks.Close( viewer );
	if ( hooks.Count() != 1 || hooks.Caption( 0, 0 ) != "Tablet Edge Feed" || !CircuitMonitorView.Live( camera ) )
		return "FAIL owned camera must supply one labeled live feed";

	viewer.Show( false, 0 );
	var surface = holder.Children.FirstOrDefault( go =>
		go.IsValid() && !go.IsDestroyed && go.Name == "Access tablet display" );
	var panel = surface?.GetComponent<Sandbox.WorldPanel>();
	if ( !panel.IsValid() || !panel.Active || Lenses().Count != 0 )
		return "FAIL standby must show the world panel without allocating a lens";

	viewer.Show( true, 0 );
	var raised = Lenses();
	if ( raised.Count != 1 ) return $"FAIL raised owned feed must open one lens, observed {raised.Count}";
	opened = raised[0];
	var capture = opened.GetComponent<CameraComponent>( true );
	if ( !capture.IsValid() || capture.IsMainCamera || capture.RenderTarget is null )
		return "FAIL raised lens has no private render target";

	viewer.Show( false, 0 );
	if ( Lenses().Count != 0 || (capture.IsValid() && (capture.Enabled || capture.RenderTarget is not null)) ||
		!panel.IsValid() || !panel.Active )
		return "FAIL lowering must release the lens and target while keeping the standby panel";

	camera.Broadcasting = false;
	if ( hooks.Count() != 1 || hooks.Caption( 0, 0 ) != "Tablet Edge Feed" || CircuitMonitorView.Live( camera ) ||
		hooks.Picture( viewer, 0, 0 ) is not null || Lenses().Count != 0 )
		return "FAIL offline owned feed must keep its label without opening a capture";

	Ownable.Set( cameraRoot, null );
	if ( hooks.Caption( 0, 0 ) != "" || hooks.Picture( viewer, 0, 0 ) is not null || Lenses().Count != 0 )
		return "FAIL ownership loss must invalidate the cached slot immediately";
	hooks.Close( viewer );
	if ( hooks.Count() != 0 ) return "FAIL provider still lists the former owner's feed after rescan";

	return "PASS owned feeds 0/1/0, standby/raised/released lenses 0/1/0, offline label retained, stale ownership slot refused";
}

try
{
	holder = new GameObject( true, "bk_gs_tablet_edge_holder" );
	holder.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
	holder.NetworkMode = NetworkMode.Never;
	holder.WorldPosition = Vector3.Up * 8000f;
	viewer = holder.AddComponent<AccessTabletView>();
	cameraRoot = new GameObject( false, "bk_gs_tablet_edge_camera" );
	cameraRoot.WorldPosition = holder.WorldPosition + Vector3.Forward * 48f;
	cameraRoot.Flags |= GameObjectFlags.NotNetworked;
	cameraRoot.NetworkMode = NetworkMode.Never;
	var entry = CircuitCatalog.Find( "display.camera" );
	var model = Model.Load( CircuitField.Root + "cctv.vmdl" );
	if ( entry is null || model is null || model.IsError ) return "FAIL authored camera fixture is unavailable";
	cameraRoot.AddComponent<ModelRenderer>().Model = model;
	var feed = (CircuitFeedCamera)entry.Create( cameraRoot );
	feed.CatalogId = entry.Id;
	feed.WireLabel = "Tablet Edge Feed";
	cameraRoot.Enabled = true;
	result = Exercise();
}
catch ( System.Exception error )
{
	result = "FAIL " + error.Message;
}
finally
{
	try
	{
		try
		{
			if ( viewer.IsValid() ) viewer.Hide();
		}
		finally
		{
			try
			{
				if ( viewer.IsValid() ) hooks.Close( viewer );
			}
			finally
			{
				try
				{
					if ( holder.IsValid() && !holder.IsDestroyed ) holder.DestroyImmediate();
				}
				finally
				{
					if ( cameraRoot.IsValid() && !cameraRoot.IsDestroyed ) cameraRoot.DestroyImmediate();
				}
			}
		}
	}
	catch ( System.Exception error )
	{
		result = "FAIL tablet edge cleanup: " + error.Message + ". Prior result: " + result;
	}
}

if ( Lenses().Count != 0 || (opened.IsValid() && !opened.IsDestroyed) ||
	(holder.IsValid() && !holder.IsDestroyed) || (cameraRoot.IsValid() && !cameraRoot.IsDestroyed) )
	return "FAIL tablet edge fixture left a camera lens or root";
return result;
