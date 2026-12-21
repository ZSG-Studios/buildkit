// Exercise the production enqueue and driver paths without owning a second scene or a tick hook.
var scene = Game.ActiveScene;
var caller = Connection.Local;
if ( !Game.IsEditor || !Game.IsPlaying || !Networking.IsHost || !scene.IsValid() ||
	scene.IsDestroyed || scene.Name != "testing_scene" || caller is null || Connection.All.Count() != 1 )
	return "FAIL bulk retirement requires the disposable solo Buildkit testing_scene";

var queue = CircuitRemoval.Queue();
if ( queue.Draining || queue.PendingCount != 0 || queue.OwnerCount != 0 )
	return "FAIL bulk retirement requires an idle production queue";

var budget = new CircuitTickBudget { Name = "bulk edge" };
var roots = new List<GameObject>();
var firstOwner = Guid.NewGuid();
var secondOwner = Guid.NewGuid();
var startDestroyed = queue.Destroyed;
var startObjects = queue.ObjectsDestroyed;

GameObject Root( string name )
{
	var root = new GameObject( true, "bk_gs_bulk_edge_" + name );
	roots.Add( root );
	root.NetworkMode = NetworkMode.Never;
	root.Flags |= GameObjectFlags.NotNetworked;
	root.WorldPosition = Vector3.Up * 8000f;
	return root;
}

bool Present( GameObject root ) => root.IsValid() && !root.IsDestroyed;
bool Untouched( GameObject root ) => Present( root ) && root.Enabled &&
	(root.Flags & GameObjectFlags.NotSaved) == 0;
bool Retired( GameObject root ) => !Present( root );

string Exercise()
{
	var aOld = Root( "a_old" );
	var aNew = Root( "a_new" );
	var bOld = Root( "b_old" );
	var bNew = Root( "b_new" );
	var child = new GameObject( aNew, true, "bk_gs_bulk_edge_child" );
	var control = Root( "unrelated" );
	CircuitRemoval.EnqueueBulk( new[] { aOld, aNew }, firstOwner );
	CircuitRemoval.EnqueueBulk( new[] { bOld, bNew }, secondOwner );
	if ( queue.PendingCount != 4 || queue.OwnerCount != 2 || queue.Destroyed != startDestroyed ||
		!Untouched( aOld ) || !Untouched( aNew ) || !Untouched( bOld ) || !Untouched( bNew ) || !child.Active )
		return "FAIL enqueue must count four pending roots without eager deactivation or destruction";

	budget.Begin( 0, true );
	if ( CircuitRemoval.Step( budget, 2 ) != 0 || queue.PendingCount != 4 || !Untouched( aNew ) || !Untouched( bNew ) )
		return "FAIL skipped window must leave both owner batches untouched";

	budget.Begin( 0, false );
	if ( CircuitRemoval.Step( budget, 2 ) != 2 || !Retired( aNew ) || (child.IsValid() && child.Active) ||
		!Untouched( aOld ) || !Untouched( bOld ) || !Untouched( bNew ) || queue.PendingCount != 3 )
		return "FAIL first window must retire newest A and its child within the two-object cap";
	if ( CircuitRemoval.Step( budget, 2 ) != 0 || queue.PendingCount != 3 )
		return "FAIL repeated call must not reopen the same object window";

	budget.Begin( 0, false );
	if ( CircuitRemoval.Step( budget, 2 ) != 2 || !Retired( bNew ) || !Retired( aOld ) ||
		!Untouched( bOld ) || queue.PendingCount != 1 )
		return "FAIL next window must give B its turn and then retire oldest A";
	budget.Begin( 0, false );
	if ( CircuitRemoval.Step( budget, 2 ) != 1 || !Retired( bOld ) || queue.PendingCount != 0 || queue.OwnerCount != 0 )
		return "FAIL last owner root did not drain";

	var live = Root( "duplicate" );
	var invalid = Root( "destroyed_before_enqueue" );
	invalid.DestroyImmediate();
	CircuitRemoval.EnqueueBulk( new GameObject[] { null, live, live, invalid }, firstOwner );
	CircuitRemoval.EnqueueBulk( new[] { live }, secondOwner );
	for ( var window = 0; window < 8 && queue.PendingCount != 0; window++ )
	{
		budget.Begin( 0, false );
		if ( CircuitRemoval.Step( budget, 1 ) > 1 ) return "FAIL malformed input bypassed the object cap";
	}
	if ( !Retired( live ) || !Untouched( control ) || queue.PendingCount != 0 || queue.OwnerCount != 0 ||
		queue.Destroyed - startDestroyed != 5 || queue.ObjectsDestroyed - startObjects != 6 )
		return "FAIL invalid or duplicate inputs did not drain exactly once, or unrelated root changed";

	var urgent = Root( "urgent" );
	var snapshot = new List<GameObject> { urgent };
	CircuitRemoval.EnqueueBulk( snapshot, firstOwner );
	snapshot.Clear();
	snapshot.Add( control );
	if ( !CircuitRemoval.IsPending( urgent ) || CircuitRemoval.IsPending( control ) || !Untouched( urgent ) )
		return "FAIL queued identity not retained after caller reuse";
	CircuitRemoval.Take( new[] { urgent }, firstOwner, null, 0 );
	if ( urgent.Enabled || (urgent.Flags & GameObjectFlags.NotSaved) == 0 || queue.PendingCount != 1 )
		return "FAIL normal undo did not immediately deactivate queued root";
	budget.Begin( 0, false );
	if ( CircuitRemoval.Step( budget, 1 ) != 1 || !Retired( urgent ) || !Untouched( control ) || queue.PendingCount != 0 )
		return "FAIL direct handover after bulk reservation";

	return "PASS pending=4/3/1/0 owners=2 caps=2/2/1 skipped=0 sameWindow=0 invalid+duplicates=1 root, overlap=1 total=6 roots/7 objects";
}

string result;
try { result = Exercise(); }
catch ( System.Exception error ) { result = "FAIL " + error.Message; }
finally
{
	// If an assertion fails, retire only this fixture's objects and let the empty-at-entry queue
	// consume the now-invalid entries through its normal driver. Never clear the global queue.
	foreach ( var root in roots )
		if ( Present( root ) ) root.DestroyImmediate();
	for ( var window = 0; window < 8 && queue.PendingCount != 0; window++ )
	{
		budget.Begin( 0, false );
		CircuitRemoval.Step( budget, 2 );
	}
}

if ( queue.PendingCount != 0 || queue.OwnerCount != 0 || roots.Any( root => Present( root ) ) )
	return "FAIL fixture cleanup incomplete: " + result;
return result + " CLEAN";
