/// <summary>Exercise extension callbacks on an isolated component in the solo Play fixture.</summary>
public static class SafeguardExtensionTests
{
	public static string Run()
	{
		var check = new SafeguardCheck();
		var scene = Game.ActiveScene;
		var actor = Connection.Local;
		var holder = scene.CreateObject( true );
		var root = scene.CreateObject( true );
		try
		{
			var host = holder.AddComponent<SafeguardHost>();
			const SafeguardAction edit = SafeguardAction.Edit;
			if ( !host.TrackSpawn( root, actor ) || !host.Can( actor, root, edit ) ) return "Extension fixture setup";
			host.Install( ( who, go, action ) => who == actor && go == root && action == (int)edit, null, null );
			check.True( !host.Can( actor, root, edit ) && host.Can( actor, root, SafeguardAction.AxisLocks ), "Scoped veto" );
			host.Install( ( who, go, action ) => throw new System.InvalidOperationException(), null, null );
			check.True( !host.Can( actor, root, edit ), "Exception fails closed" );
			host.Install( ( who, go, action ) => { host.Install( null, null, null ); return false; }, null, null );
			check.True( !host.Can( actor, root, edit ) && host.Can( actor, root, edit ), "Policy replacement invalidates pending decision" );
			bool nested = true;
			host.Install( ( who, go, action ) => { nested = host.Can( who, go, edit ); return false; }, null, null );
			check.True( !host.Can( actor, root, edit ) && !nested, "Reentrant checks fail closed" );
		}
		finally
		{
			holder.Destroy();
			root.Destroy();
		}
		return check.Result();
	}
}
