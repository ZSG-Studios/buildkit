// One case per ordinary fixed window. 0 exact, 1 wrong return stamp, 2 wrong outgoing stamp,
// 3 partner repurposed, 4 foreign child, 5 foreign component, 6 partner tag removed.
int mode = __MODE__;
var scene = Game.ActiveScene;
var state = CircuitSystem.State();
if ( !Networking.IsHost || Connection.All.Count() != 1 || Connection.Local == null ||
	!scene.IsValid() || state.Stepping || state.GroupQueue.Count != 0 || state.GroupQueued.Count != 0 ||
	!state.Grouping.Has() || state.GroupChecks + 2 > CircuitGrouping.DrainChecks() ||
	(CircuitPolicy.Current().GroupChecksPerTick > 0 && state.GroupChecks >= CircuitPolicy.Current().GroupChecksPerTick) )
	return "SKIP requires solo host and available empty grouping lane";
if ( mode < 0 || mode > 6 ) return "FAIL unknown mode";
GameObject a = null, b = null, first = null, second = null;
try
{
	a = new GameObject( true, "sg_probe_group_a" );
	b = new GameObject( true, "sg_probe_group_b" );
	CircuitGrouping.Ensure( a, b );
	first = a.Children.SingleOrDefault();
	second = b.Children.SingleOrDefault();
	if ( !first.IsValid() || !second.IsValid() ) return "FAIL pair missing";
	var left = first.GetComponent<ManualLink>( true );
	var right = second.GetComponent<ManualLink>( true );
	if ( !CircuitGrouping.IsStamped( left ) || !CircuitGrouping.IsStamped( right ) ||
		left.SignalTarget != right || right.SignalTarget != left || left.Body != second || right.Body != first )
		return "FAIL initial reciprocity";
	var firstId = first.Id;
	var secondId = second.Id;
	var stockA = new GameObject( a, true, "link" );
	var stockB = new GameObject( b, true, "link" );
	var sa = stockA.AddComponent<ManualLink>();
	var sb = stockB.AddComponent<ManualLink>();
	sa.Body = stockB;
	sb.Body = stockA;
	CircuitGrouping.Release( a, b );
	CircuitGrouping.Release( a, b );
	if ( state.GroupQueue.Count != 1 || state.GroupQueued.Count != 1 || !state.GroupQueued.Contains( first ) )
		return "FAIL duplicate queue";
	// Mutate after enqueue. Each stamp alone still passes IsStamped in cases 1 and 2.
	GameObject foreign = null;
	BoxCollider extra = null;
	if ( mode == 1 ) right.SignalTarget = sa;
	if ( mode == 2 ) left.SignalTarget = sb;
	if ( mode == 3 ) right.SignalInputId = "A";
	if ( mode == 4 ) foreign = new GameObject( second, true, "foreign" );
	if ( mode == 5 ) extra = first.AddComponent<BoxCollider>();
	if ( mode == 6 ) second.Tags.Remove( CircuitGrouping.Tag );
	var checks = state.GroupChecks;
	CircuitGrouping.StepDrain();
	if ( state.GroupQueue.Count != 0 || state.GroupQueued.Count != 0 || state.GroupChecks != checks + 1 )
		return "FAIL drain accounting";
	if ( !stockA.IsValid() || !stockB.IsValid() || stockA.IsDestroyed || stockB.IsDestroyed ||
		stockA.Parent != a || stockB.Parent != b || sa.Body != stockB || sb.Body != stockA )
		return "FAIL unrelated stock pair changed";
	if ( mode == 0 )
	{
		if ( first.IsValid() && !first.IsDestroyed || a.Children.Contains( first ) )
			return "FAIL exact pair not retired from source";
	}
	else
	{
		if ( !first.IsValid() || !second.IsValid() || first.IsDestroyed || second.IsDestroyed ||
			first.Parent != a || second.Parent != b || first.Id != firstId || second.Id != secondId ||
			left.Body != second || right.Body != first || left.SignalTarget != (mode == 2 ? sb : right) ||
			right.SignalTarget != (mode == 1 ? sa : left) || (mode == 3 && right.SignalInputId != "A") ||
			(mode == 4 && (!foreign.IsValid() || foreign.Parent != second)) ||
			(mode == 5 && !extra.IsValid()) || (mode == 6 && second.Tags.Has( CircuitGrouping.Tag )) )
			return "FAIL modified pair was retired or changed";
	}
	return $"PASS mode={mode} drained=1 stock=intact roots={a.Id},{b.Id} ends={firstId},{secondId} stockIds={stockA.Id},{stockB.Id}";
}
finally
{
	// Never drain other callers. A normal deferred destroy retires its partner via ManualLink.OnDestroy.
	if ( first is not null && state.GroupQueue.Count == 1 && state.GroupQueued.Contains( first ) &&
		state.GroupQueue.Peek() == first )
	{
		state.GroupQueue.Dequeue();
		state.GroupQueued.Remove( first );
	}
	if ( first.IsValid() && !first.IsDestroyed ) first.DestroyImmediate();
	if ( second.IsValid() && !second.IsDestroyed ) second.DestroyImmediate();
	if ( a.IsValid() && !a.IsDestroyed ) a.DestroyImmediate();
	if ( b.IsValid() && !b.IsDestroyed ) b.DestroyImmediate();
}
