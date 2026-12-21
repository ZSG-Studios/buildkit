var live = Game.ActiveScene;
var me = Connection.Local;
if ( !Networking.IsHost || me is null || Connection.All.Count() != 1 || !live.IsValid() || live.Name != "testing_scene" )
	return "BLOCKED solo testing_scene required";
var queue = BlueprintRemoval.Queue();
var policy = BlueprintPolicy.Current();
var allow = policy.Allow;
var slice = policy.ReadSliceObjects;
var cap = policy.PrepareObjectsPerTick;
var ms = policy.PasteMsPerTick;
var removeMs = policy.RemovalMsPerTick;
var removeCap = policy.RemoveObjectsPerTick;
var callers = BlueprintCallers.Count();
var watched = BlueprintUndoBundle.Watched();
var indexed = BlueprintUndoBundle.Indexed();
if ( slice < 1 || slice > 16 || queue.PendingCount != 0 || queue.OwnerCount != 0 ||
	watched != 0 || indexed != 0 || !BlueprintOwners.IsEmpty() ||
	BlueprintPasteDriver.Running( live ) != 0 || BlueprintPasteDriver.Queued( live ) != 0 )
	return "BLOCKED busy Blueprint or unsupported slice size";
var scene = new Scene();
var sources = new List<GameObject>();
var copies = new List<GameObject>();
var session = new BlueprintCaller();
BlueprintPasteDriver driver = null;
BlueprintPasteJob job = null;
var outcome = "FAIL incomplete";
var clean = false;
try
{
	for ( var i = 0; i <= slice; i++ )
	{
		var root = scene.CreateObject( true );
		sources.Add( root );
		root.WorldPosition = Vector3.Right * (i * 32);
		root.AddComponent<ModelRenderer>().Model = Model.Cube;
		root.AddComponent<BoxCollider>().Scale = new Vector3( 8, 8, 8 );
	}
	var pose = new Transform( Vector3.Zero );
	var data = BlueprintData.Read( BlueprintData.Write( DuplicationData.CreateFromObjects( sources, pose ), pose ) );
	if ( data is null || data.Count != slice + 1 ) outcome = "FAIL capture";
	else
	{
		driver = BlueprintPasteDriver.For( scene );
		job = new BlueprintPasteJob( scene, null, data, new Transform( Vector3.Up * 200 ), true, true )
			{ OwnerId = me.Id, Clusters = BlueprintClusters.Find( data.Objects ) };
		session.Job = job;
		driver.Enqueue( job );
		driver.NewTick();
		var reason = job.PrepareStep( driver );
		copies.AddRange( job.Roots );
		var partial = reason is null && copies.Count == slice && job.IsReading && !job.IsPrepared && driver.Holds( job ) &&
			job.Spawned == 0 && copies.All( x => x.IsValid() && !x.IsDestroyed && !x.Enabled && !x.Network.Active );
		driver.StepRemoval( true );
		session.Stop();
		session.Stop();
		job.Cancel();
		var pending = queue.PendingCount == slice && queue.OwnerCount == 1 &&
			copies.All( x => x.IsValid() && !x.IsDestroyed && !x.Enabled && BlueprintRemoval.IsPending( x ) );
		driver.StepPastes( true );
		var retired = job.IsDone && job.IsCancelled && !driver.Holds( job ) && job.Spawned == 0;
		for ( var i = 0; i < 32 && queue.PendingCount > 0; i++ ) driver.StepRemoval( false );
		var gone = copies.All( x => !x.IsValid() || x.IsDestroyed ) && queue.PendingCount == 0 && queue.OwnerCount == 0;
		var intact = sources.All( x => x.IsValid() && !x.IsDestroyed && x.Enabled );
		outcome = (partial && pending && retired && gone && intact ? "PASS" : "FAIL") +
			" read=" + copies.Count + " partial=" + partial + " pending=" + pending +
			" retired=" + retired + " gone=" + gone + " originals=" + intact + " reason=" + reason;
	}
}
finally
{
	try
	{
		if ( job is not null && !job.IsDone ) job.Cancel();
		if ( driver.IsValid() )
		{
			driver.StepPastes( true );
			for ( var i = 0; i < 32 && queue.PendingCount > 0; i++ ) driver.StepRemoval( false );
		}
	}
	finally
	{
		if ( job is not null )
			foreach ( var root in job.Roots )
				if ( root.IsValid() && !root.IsDestroyed && !BlueprintRemoval.IsPending( root ) ) root.DestroyImmediate();
		scene.Destroy();
		clean = sources.All( x => !x.IsValid() || x.IsDestroyed ) && copies.All( x => !x.IsValid() || x.IsDestroyed ) &&
			queue.PendingCount == 0 && queue.OwnerCount == 0 && BlueprintOwners.IsEmpty() &&
			BlueprintCallers.Count() == callers && BlueprintUndoBundle.Watched() == watched &&
			BlueprintUndoBundle.Indexed() == indexed && policy == BlueprintPolicy.Current() &&
			policy.Allow == allow && policy.ReadSliceObjects == slice && policy.PrepareObjectsPerTick == cap &&
			policy.PasteMsPerTick == ms && policy.RemovalMsPerTick == removeMs && policy.RemoveObjectsPerTick == removeCap;
	}
}
return (clean ? "" : "FAIL disposal ") + outcome + " clean=" + clean;
