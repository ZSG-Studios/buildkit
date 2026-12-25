new SafeguardProtectionHost().Bind();

/// <summary>Decides on the host who may move, tool or carry a build.</summary>
public sealed class SafeguardProtectionHost : SafeguardProtectionApi
{
	// Walking the scene for welds and ropes is too dear for every physics step.
	readonly List<GameObject> from = new();
	readonly List<GameObject> to = new();
	Scene linked;
	double linksUntil;

	public void Bind() => SafeguardProtection.State().Host = this;

	/// <summary>Everything joined to the root must be the caller's, or open to them.</summary>
	public override bool Allows( Connection caller, GameObject root )
	{
		var ledger = SafeguardHost.For( root.Scene );
		if ( !ledger.IsValid() || !ledger.Protection ) return true;
		if ( root.Scene != linked || RealTime.Now >= linksUntil )
		{
			linked = root.Scene;
			linksUntil = RealTime.Now + 0.5;
			from.Clear();
			to.Clear();
			SafeguardLinks.Collect( linked, from, to );
		}
		foreach ( var part in SafeguardLinks.Assembly( from, to, root ) )
			if ( !Owns( ledger, caller, part ) ) return false;
		return true;
	}

	/// <summary>One root without its joints: the caller's, ownerless, or vouched for by the ledger.</summary>
	public static bool Owns( SafeguardHost ledger, Connection caller, GameObject root )
	{
		foreach ( var item in root.Components.GetAll<Ownable>( FindMode.EverythingInSelfAndDescendants ) )
			if ( item.Owner is { } other && other != caller && item.GameObject.Components.Get<Player>( FindMode.EverythingInSelfAndAncestors ) is null )
				return false;
		if ( ledger.AllowsExisting( caller, root, SafeguardAction.Edit ) ) return true;
		// The ledger cannot vouch for a build whose parts changed, such as a seat with someone in it. Its owner keeps it.
		var mine = root.Components.Get<Ownable>( FindMode.EverythingInSelf );
		return ledger.Owner( root ) is null && mine.IsValid() && mine.Owner == caller;
	}

	/// <summary>Tag every owned root while protection is on, and untag them when it is off.</summary>
	public static void Mark( Scene scene, bool on )
	{
		if ( on )
		{
			foreach ( var item in scene.GetAllComponents<Ownable>() )
			{
				var root = item.GameObject.Root;
				if ( item.Owner is null || root.Tags.Has( SafeguardProtection.Tag ) || root.GetComponent<Player>( true ).IsValid() ) continue;
				SafeguardPhysicsTags.SetTag( root, SafeguardProtection.Tag, true );
			}
		}
		else
		{
			foreach ( var go in scene.FindAllWithTag( SafeguardProtection.Tag ).ToArray() )
				SafeguardPhysicsTags.SetTag( go, SafeguardProtection.Tag, false );
		}
		SafeguardGuard.Ensure( scene );
	}

	/// <summary>A tool action on what the player aims at. Sandbox names no target, so the host looks for itself.</summary>
	public static bool Aimed( Connection caller, ToolMode tool )
	{
		var player = tool.Player;
		if ( SafeguardProtection.Exempt( caller ) || !player.IsValid() ) return true;
		var ray = player.EyeTransform.ForwardRay;
		var hit = tool.Scene.Trace.Ray( ray.Position, ray.Project( 8192f ) ).IgnoreGameObjectHierarchy( player.GameObject )
			.WithoutTags( "trigger" ).Run();
		return !hit.Hit || !hit.GameObject.IsValid() || SafeguardProtection.Allows( caller, hit.GameObject.Root );
	}

	/// <summary>Undo a weld, rope or attachment that reaches into another player's build.</summary>
	public static void Unjoin( Connection caller, List<GameObject> created )
	{
		if ( SafeguardProtection.Exempt( caller ) || created is null ) return;
		var reached = new List<GameObject>();
		foreach ( var go in created )
		{
			if ( !go.IsValid() ) continue;
			reached.Add( go.Root );
			foreach ( var part in go.Components.GetAll( FindMode.EverythingInSelfAndDescendants ) )
			{
				if ( part is ManualLink link ) reached.Add( link.Body?.Root );
				if ( part is VerletRope rope ) reached.Add( rope.Attachment?.Root );
				if ( part is Joint joint )
				{
					reached.Add( joint.Body?.Root );
					reached.Add( joint.AnchorBody?.Root );
				}
			}
		}
		foreach ( var root in reached )
		{
			if ( !root.IsValid() || SafeguardProtection.Allows( caller, root ) ) continue;
			foreach ( var go in created )
				if ( go.IsValid() ) go.Destroy();
			return;
		}
	}
}
