/// <summary>Exercise a consumer against the active host without replacing installed extensions.</summary>
public static class SafeguardHostTests
{
	public static string Run()
	{
		var check = new SafeguardCheck();
		var scene = Game.ActiveScene;
		var actor = Connection.Local;
		var host = scene.GetAllComponents<SafeguardHost>().SingleOrDefault();
		if ( !host.IsValid() || SafeguardHost.For( scene ) != host ) return "Expected one mounted Safeguard listener";
		var root = scene.CreateObject( true );
		var child = scene.CreateObject( true );
		child.Parent = root;
		var other = scene.CreateObject( true );
		try
		{
			const SafeguardAction edit = SafeguardAction.Edit;
			check.True( host.AllowsExisting( actor, other, edit ) && !host.Can( actor, other, edit ), "Untracked is neutral, never an explicit grant" );
			check.True( host.AllowsExisting( null, other, edit ) && !host.AllowsExisting( actor, other, (SafeguardAction)99 ), "Invalid request" );
			check.True( !host.Can( actor, root, edit ) && !host.TrackSpawn( root, null ), "Unregistered root" );
			check.True( !host.TrackSpawn( scene, actor ) && !host.TrackSpawn( child, actor ), "Only prop roots" );
			var initial = new GameObject( root, false, "initial link" );
			initial.Flags |= GameObjectFlags.NotNetworked;
			initial.NetworkMode = NetworkMode.Never;
			initial.AddComponent<ManualLink>().Body = child;
			Ownable.Set( initial, actor );
			initial.Enabled = true;
			check.True( host.TrackSpawn( root, actor ) && host.Owner( child ) == actor, "Spawn binds descendants" );
			check.True( !host.AllowsKeypad( actor, root ) && !host.AllowsKeypad( actor, other ) &&
				!host.AllowsExisting( actor, other, SafeguardAction.Keypad ) &&
				!host.Trust( actor, actor, SafeguardAction.Keypad, true ), "Keypad requires an explicit guest grant" );
			check.True( !host.Can( actor, initial, edit ) && !host.AllowsExisting( actor, initial, edit ), "Initial link has no rights" );
			initial.Parent = null;
			initial.Destroy();
			check.True( host.Can( actor, child, edit ) && !host.Can( null, root, edit ) && !host.AllowsExisting( null, child, edit )
				&& !host.Can( actor, root, (SafeguardAction)99 ), "Valid caller and action required" );
			check.True( !host.SetGrant( actor, root, actor, SafeguardAction.AxisLocks, true )
				&& !host.Trust( actor, actor, SafeguardAction.Collisions, true ), "No self grants" );
			other.Parent = root;
			check.True( !host.Can( actor, root, edit ) && !host.Can( actor, other, edit ), "Hierarchy change invalidates membership" );
			check.True( !host.AllowsExisting( actor, other, edit ), "New member cannot bypass ledger" );
			other.Parent = null;
			child.Parent = other;
			check.True( !host.AllowsExisting( actor, child, edit ) && !host.AllowsExisting( actor, other, edit ), "Moved member and containing root are stale" );
			child.Parent = root;
			check.True( host.AllowsExisting( actor, child, edit ), "Original membership restored" );
			check.True( SafeguardLinks.Isolated( scene, root ), "Standalone root" );
			var metadata = new GameObject( root, false, "host link" );
			metadata.Flags |= GameObjectFlags.NotNetworked;
			metadata.NetworkMode = NetworkMode.Never;
			var outgoing = metadata.AddComponent<ManualLink>();
			outgoing.Body = other;
			metadata.Enabled = true;
			check.True( host.AllowsExisting( actor, root, edit ) && !host.AllowsExisting( actor, metadata, edit )
				&& host.Owner( metadata ) == null, "A new local link is metadata only" );
			Ownable.Set( metadata, actor );
			check.True( host.TrackSpawn( root, actor ) && host.Can( actor, child, edit )
				&& !host.Can( actor, metadata, edit ), "Same-owner link leaves preserve original membership" );
			check.True( !SafeguardLinks.Isolated( scene, root ), "Link still prevents cross-root delegation" );
			metadata.AddComponent<BoxCollider>().Enabled = false;
			check.True( !host.Can( actor, root, edit ), "Even disabled extra components invalidate the exception" );
			metadata.Parent = null;
			metadata.Destroy();
			check.True( host.Can( actor, root, edit ) && host.Owner( child ) == actor, "Link removal restores exact membership" );
			var incoming = other.AddComponent<ManualLink>();
			incoming.Body = child;
			check.True( !SafeguardLinks.Isolated( scene, root ), "Incoming link prevents delegation" );
			incoming.Enabled = false;
			check.True( !SafeguardLinks.Isolated( scene, root ), "Disabled incoming link prevents delegation" );
			check.True( host.MarkPaid( root ) && !host.AllowsExisting( actor, child, SafeguardAction.Duplicate ) && !host.Can( actor, child, SafeguardAction.Delete )
				&& !host.Can( actor, root, SafeguardAction.Duplicate ) && host.Can( actor, root, edit ), "Paid root" );
			root.Destroy();
			check.True( !host.Can( actor, root, edit ) && !host.AllowsExisting( actor, root, edit ), "Destroyed root" );
		}
		finally
		{
			if ( root.IsValid() && !root.IsDestroyed ) root.Destroy();
			if ( other.IsValid() && !other.IsDestroyed ) other.Destroy();
		}
		return check.Result();
	}
}
