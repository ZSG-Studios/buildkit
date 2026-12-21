var scene = Game.ActiveScene;
var actor = Connection.Local;
if ( !Game.IsEditor || !Game.IsPlaying || !Networking.IsHost ||
	!scene.IsValid() || scene.IsDestroyed || scene.Name != "testing_scene" ||
	actor == null || Connection.All.Count() != 1 || Connection.Find( actor.Id ) != actor )
	return "Requires the disposable solo Buildkit testing_scene.";

GameObject holder = null;
GameObject root = null;
GameObject sibling = null;
try
{
	holder = new GameObject( false, "bk_sg_owner_identity_holder" );
	root = new GameObject( true, "bk_sg_owner_identity_root" );
	sibling = new GameObject( true, "bk_sg_owner_identity_control" );
	var guard = holder.AddComponent<SafeguardHost>();
	const SafeguardAction edit = SafeguardAction.Edit;
	var original = Ownable.Set( root, actor );
	Ownable.Set( sibling, actor );
	if ( !guard.TrackSpawn( root, actor ) || !guard.TrackSpawn( sibling, actor ) ||
		!guard.AllowsExisting( actor, root, edit ) || !guard.AllowsExisting( actor, sibling, edit ) )
		return "Fixture could not establish both initial permissions.";

	original.Destroy();
	var replacement = Ownable.Set( root, actor );

	if ( !replacement.IsValid() || replacement == original ||
		root.GetComponent<Ownable>( true ) != replacement || replacement.Owner != actor )
		return "Fixture could not observe the exact replacement Ownable in the same call.";
	if ( guard.Owner( root ) != null || guard.TrackSpawn( root, actor ) ||
		guard.Can( actor, root, edit ) || guard.AllowsExisting( actor, root, edit ) )
		return "Replacement Ownable inherited authority from the stale ledger.";
	if ( guard.Owner( sibling ) != actor || !guard.AllowsExisting( actor, sibling, edit ) )
		return "Unchanged sibling lost its authority.";

	return "PASS replacement owner refused and unchanged sibling permitted";
}
finally
{
	if ( holder.IsValid() ) holder.Destroy();
	if ( root.IsValid() ) root.Destroy();
	if ( sibling.IsValid() ) sibling.Destroy();
}
