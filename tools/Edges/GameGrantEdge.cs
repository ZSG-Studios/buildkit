// One synchronous solo fixture. A private game policy can narrow stock rights, never widen them.
// Use the real connected recipient in an isolated grant table, without inventing another session.
var scene = Game.ActiveScene;
var actor = Connection.Local;
if ( !Networking.IsHost || !scene.IsValid() || scene.IsDestroyed || scene.Name != "testing_scene" ||
	actor == null || Connection.All.Count() != 1 || !SafeguardGrants.Online( actor ) )
	return "FAIL GameGrantEdge requires solo Buildkit Play";

var circuit = CircuitBuildGuard.Current();
var blueprint = BlueprintBuildGuard.Current();
var stack = StackBuildGuard.Current();
var align = AlignBuildGuard.Current();
GameObject holder = null;
GameObject root = null;
GameObject control = null;
var installed = false;
var checks = 0;
var visits = 0;
var outcome = "FAIL incomplete fixture";
try
{
	holder = new GameObject( false, "bk_game_grant_host" );
	var host = holder.AddComponent<SafeguardHost>();
	root = new GameObject( true, "bk_game_grant_build" );
	var child = new GameObject( root, true, "bk_game_grant_part" );
	control = new GameObject( true, "bk_game_grant_control" );
	if ( !host.TrackSpawn( root, actor ) || !host.TrackSpawn( control, actor ) ||
		!OwnableExtensions.HasAccess( child, actor ) || host.Owner( child ) != actor )
		return "FAIL could not establish owned build and control";

	const SafeguardAction locks = SafeguardAction.AxisLocks;
	const SafeguardAction collisions = SafeguardAction.Collisions;
	const SafeguardAction edit = SafeguardAction.Edit;
	const SafeguardAction copy = SafeguardAction.Duplicate;
	if ( host.SetGrant( actor, root, actor, locks, true ) || host.Trust( actor, actor, collisions, true ) ||
		host.Can( null, child, edit ) || host.Can( actor, root, (SafeguardAction)99 ) )
		return "FAIL self grant or invalid caller/action accepted";

	var grants = new SafeguardGrants();
	if ( !grants.Change( actor, locks, true, RealTime.Now, 60, 1 ) ||
		!grants.Change( actor, collisions, true, RealTime.Now, 60, 1 ) ||
		grants.Change( actor, edit, true, RealTime.Now, 60, 1 ) ||
		grants.Change( actor, copy, true, RealTime.Now, 60, 1 ) )
		return "FAIL grant table did not restrict actions";

	// Independent game restrictions apply to the owner too. Edit and copy require
	// separate game approvals, never inferred from a narrow grant.
	bool restricted = false;
	bool editApproved = true;
	bool copyApproved = true;
	System.Func<Connection, GameObject, int, bool> veto = ( who, go, action ) =>
	{
		if ( go.Root != root ) return false;
		if ( who != actor || restricted ) return true;
		if ( action == (int)edit ) return !editApproved;
		if ( action == (int)copy ) return !copyApproved;
		if ( action == (int)locks || action == (int)collisions )
			return !grants.Allows( who, (SafeguardAction)action, RealTime.Now, 1 );
		return true;
	};
	host.Install( new EdgePolicy { Veto = veto } );
	if ( !host.Can( actor, child, locks ) || !host.Can( actor, child, collisions ) ||
		host.Can( actor, root, SafeguardAction.Delete ) ) return "FAIL initial scoped rights";
	restricted = true;
	if ( host.Can( actor, child, locks ) || host.Can( actor, root, collisions ) ||
		!grants.Allows( actor, locks, RealTime.Now, 1 ) || !host.Can( actor, control, locks ) )
		return "FAIL game restriction failed to deny an active grant or affected the control";
	restricted = false;
	if ( !grants.Change( actor, locks, false, RealTime.Now, 60, 1 ) ||
		host.Can( actor, child, locks ) || !host.Can( actor, child, collisions ) )
		return "FAIL per-action revocation";
	if ( !grants.Refresh( RealTime.Now, 0 ) || host.Can( actor, root, collisions ) )
		return "FAIL lowering then raising cap revived a grant";

	System.Func<Connection, GameObject, bool, bool> gate = ( who, go, duplicate ) =>
	{
		visits++;
		return host.AllowsExisting( who, go, duplicate ? copy : edit );
	};
	installed = true;
	CircuitBuildGuard.Install( ( who, go, dup ) => (circuit == null || circuit( who, go, dup )) && gate( who, go, dup ) );
	BlueprintBuildGuard.Install( ( who, go, dup ) => (blueprint == null || blueprint( who, go, dup )) && gate( who, go, dup ) );
	StackBuildGuard.Install( ( who, go, dup ) => (stack == null || stack( who, go, dup )) && gate( who, go, dup ) );
	AlignBuildGuard.Install( ( who, go, dup ) => (align == null || align( who, go, dup )) && gate( who, go, dup ) );

	// Read again at commit through the same installed callbacks, with no rebind between phases.
	for ( int phase = 0; phase < 5; phase++ )
	{
		editApproved = phase != 1 && phase != 3;
		copyApproved = phase != 2 && phase != 3;
		for ( int row = 0; row < 3; row++ )
		{
			var target = row == 0 ? root : row == 1 ? child : control;
			for ( int kind = 0; kind < 2; kind++ )
			{
				var duplicate = kind == 1;
				var expected = row == 2 || (duplicate ? copyApproved : editApproved);
				var before = visits;
				if ( CircuitBuildGuard.Allows( actor, target, duplicate ) != expected ||
					BlueprintBuildGuard.Allows( actor, target, duplicate ) != expected ||
					StackBuildGuard.Allows( actor, target, duplicate ) != expected ||
					AlignBuildGuard.Allows( actor, target, duplicate ) != expected || visits - before != 4 )
					return $"FAIL guard phase={phase} target={row} duplicate={duplicate} expected={expected} visits={visits - before}";
				checks += 4;
			}
		}
	}

	// Replace the policy inside an in-flight decision. Its stale affirmative result must be discarded.
	host.Install( new EdgePolicy { Veto = ( who, go, action ) =>
	{
		editApproved = false;
		host.Install( new EdgePolicy { Veto = veto } );
		return false;
	} } );
	if ( CircuitBuildGuard.Allows( actor, child, false ) || BlueprintBuildGuard.Allows( actor, root, false ) ||
		StackBuildGuard.Allows( actor, child, false ) || AlignBuildGuard.Allows( actor, root, false ) ||
		!host.Can( actor, control, edit ) || !host.Can( actor, child, copy ) )
		return "FAIL in-flight revocation or unrelated access";
	outcome = $"PASS game veto over live grant, scoped revoke and cap trim, guard checks={checks}, in-flight revocations=4, visits={visits}";
}
catch ( Exception e )
{
	outcome = "FAIL GameGrantEdge " + e.Message;
}
finally
{
	if ( installed )
	{
		CircuitBuildGuard.Install( circuit );
		BlueprintBuildGuard.Install( blueprint );
		StackBuildGuard.Install( stack );
		AlignBuildGuard.Install( align );
	}
	if ( holder.IsValid() ) holder.DestroyImmediate();
	if ( root.IsValid() ) root.DestroyImmediate();
	if ( control.IsValid() ) control.DestroyImmediate();
}
if ( CircuitBuildGuard.Current() != circuit || BlueprintBuildGuard.Current() != blueprint ||
	StackBuildGuard.Current() != stack || AlignBuildGuard.Current() != align )
	return "FAIL previous callbacks not restored";
return outcome;

public sealed class EdgePolicy : SafeguardHostPolicy
{
	public System.Func<Connection, GameObject, int, bool> Veto;
	public override bool Deny( Connection caller, GameObject target, int action ) => Veto( caller, target, action );
}
