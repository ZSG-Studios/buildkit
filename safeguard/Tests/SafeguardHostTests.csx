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
			var stranger = scene.CreateObject( true );
			Ownable.Set( stranger, null );
			stranger.Parent = root;
			check.True( !host.Can( actor, root, edit ) && !host.Can( actor, stranger, edit ) &&
				!host.AllowsExisting( actor, stranger, edit ), "An object that is not yours makes the build refuse" );
			stranger.DestroyImmediate();
			other.Parent = root;
			check.True( host.Can( actor, root, edit ) && host.Can( actor, other, edit ), "A part added to your build joins it" );
			other.Parent = null;
			child.Parent = other;
			check.True( !host.AllowsExisting( actor, child, edit ) && !host.AllowsExisting( actor, other, edit ), "Moved member and containing root are stale" );
			child.Parent = root;
			check.True( host.AllowsExisting( actor, child, edit ), "Original membership restored" );
			check.True( SafeguardLinks.Isolated( scene, root ), "Standalone root" );
			var weld = new GameObject( child, false, "weld" );
			var end = new GameObject( root, true, "weld" );
			weld.AddComponent<FixedJoint>().Body = end;
			weld.Enabled = true;
			check.True( host.Can( actor, root, edit ) && host.Can( actor, end, edit ) && host.Owner( weld ) == actor, "A weld joins its build" );
			weld.DestroyImmediate();
			end.DestroyImmediate();
			check.True( host.Can( actor, root, edit ), "and undoing it leaves the build whole" );
			var trail = new GameObject( root, false, "trail" );
			trail.AddComponent<TrailRenderer>();
			trail.Enabled = true;
			check.True( host.Can( actor, root, edit ), "A trail on your own build leaves it yours" );
			trail.DestroyImmediate();
			var unknown = new GameObject( root, true, "unknown" );
			unknown.AddComponent<PointLight>();
			check.True( host.Can( actor, root, edit ) && host.Can( actor, unknown, edit ), "A child of an unknown kind is part of your build" );
			unknown.DestroyImmediate();
			var body = scene.CreateObject( true );
			body.AddComponent<Rigidbody>().MotionEnabled = false;
			body.Parent = root;
			check.True( !host.Can( actor, root, edit ) && !host.Can( actor, body, edit ), "A body of nobody's is not taken in" );
			Ownable.Set( body, actor );
			check.True( host.Can( actor, root, edit ) && host.Can( actor, body, edit ), "A body of your own joins" );
			body.DestroyImmediate();
			var across = new GameObject( child, false, "weld" );
			var far = new GameObject( other, true, "weld" );
			across.AddComponent<FixedJoint>().Body = far;
			across.Enabled = true;
			check.True( host.Can( actor, across, edit ) && !host.Can( actor, other, edit ) && !host.Can( actor, far, edit ) &&
				host.Owner( other ) == null && host.Owner( far ) == null, "A weld to another object does not bring it in" );
			across.DestroyImmediate();
			far.DestroyImmediate();
			var loose = scene.CreateObject( true );
			loose.AddComponent<Rigidbody>().MotionEnabled = false;
			loose.AddComponent<FixedJoint>().Body = child;
			Ownable.Set( loose, null );
			loose.Parent = root;
			check.True( !host.Can( actor, root, edit ) && !host.Can( actor, loose, edit ), "A welded body that is not yours is not taken in" );
			loose.DestroyImmediate();
			check.True( host.Can( actor, root, edit ), "Without it the build is whole" );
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
			check.True( host.Can( actor, root, edit ) && host.Can( actor, metadata, edit ), "A link with more on it is an ordinary part" );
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
