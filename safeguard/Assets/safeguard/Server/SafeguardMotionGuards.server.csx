/// <summary>Host throw limits, collision and motion budgets, and lag response.</summary>
public sealed class SafeguardMotionGuards
{
	readonly SafeguardGuardLog log = new();
	public SafeguardGuardLog LogState => log;
	private readonly Dictionary<Guid, List<SafeguardPropSafety>> unfrozenByOwner = new();
	private readonly List<SafeguardPropSafety> unfrozen = new();
	private RealTimeSince sinceGuard = 10, sinceSpamWindow, sinceLagAction = 60;
	private double lastFrame = double.NaN;
	private int lagFrames;

	/// <summary>Host: slow (or freeze) a prop a player let go of, threw or punted, for as long as Sandbox counts it as thrown.</summary>
	public void LimitThrow( SafeguardPropSafety safety, SafeguardPhysicsRules current )
	{
		if ( safety.Held ) return;
		var root = safety.GameObject;
		if ( DamageBlame.GetThrownVelocity( root ) is null || SafeguardBodies.DrivenVehicle( root ) ) return;

		var max = (float)current.MaxThrowSpeed;
		var speed = SafeguardBodies.Speed( root );
		if ( speed <= max ) return;

		if ( current.FreezeThrowAbove > 0 && speed > current.FreezeThrowAbove )
		{
			SafeguardBodies.Freeze( root );
			log.Report( $"throw:{OwnerKey( root )}", $"froze {Describe( root )}: thrown at {speed:0} u/s (limit {current.FreezeThrowAbove})" );
			return;
		}

		var scale = max / speed;
		foreach ( var body in root.Components.GetAll<Rigidbody>( FindMode.EnabledInSelfAndDescendants ) )
		{
			if ( !body.MotionEnabled ) continue;
			body.Velocity *= scale;
			body.AngularVelocity *= scale;
		}
	}

	public void Guard( List<SafeguardPropSafety> tracked, SafeguardPhysicsRules current )
	{
		if ( sinceSpamWindow >= 1f ) SpamGuard( tracked, current );
		if ( sinceGuard < 0.5f ) return;
		sinceGuard = 0;
		BrokenGuard( tracked );
		UnfrozenGuard( tracked, current );
	}

	/// <summary>
	/// Crash guard: a player-made prop whose position or motion is no longer a finite number (an exploded constraint, a
	/// degenerate shape) is removed before it can poison the physics step for everyone.
	/// </summary>
	private void BrokenGuard( List<SafeguardPropSafety> tracked )
	{
		foreach ( var safety in tracked )
		{
			if ( !safety.IsValid() ) continue;
			var root = safety.GameObject;
			if ( !root.IsValid() || root.IsDestroyed || Finite( root ) ) continue;
			Log.Warning( $"[safeguard.physics] removed {Describe( root )}: its physics state is not a finite number" );
			root.Destroy();
		}
	}

	private static bool Finite( GameObject root )
	{
		if ( !root.WorldPosition.IsFinite || !root.WorldRotation.IsFinite ) return false;
		foreach ( var body in root.Components.GetAll<Rigidbody>( FindMode.EnabledInSelfAndDescendants ) )
		{
			if ( !body.WorldPosition.IsFinite || (body.MotionEnabled && (!body.Velocity.IsFinite || !body.AngularVelocity.IsFinite)) ) return false;
		}
		return true;
	}

	private void SpamGuard( List<SafeguardPropSafety> tracked, SafeguardPhysicsRules current )
	{
		var window = Math.Max( 1f, (float)sinceSpamWindow );
		sinceSpamWindow = 0;
		foreach ( var safety in tracked )
		{
			var rate = safety.Collisions / window;
			safety.Collisions = 0;
			if ( current.CollisionSpamPerSecond <= 0 || rate <= current.CollisionSpamPerSecond ) continue;
			var root = safety.GameObject;
			if ( SafeguardBodies.DrivenVehicle( root ) || !Unfrozen( root ) ) continue;
			SafeguardBodies.Freeze( root );
			log.Report( $"spam:{OwnerKey( root )}", $"froze {Describe( root )}: {rate:0} collisions a second (limit {current.CollisionSpamPerSecond})" );
		}
	}

	private void UnfrozenGuard( List<SafeguardPropSafety> tracked, SafeguardPhysicsRules current )
	{
		unfrozenByOwner.Clear();
		unfrozen.Clear();
		foreach ( var safety in tracked )
		{
			if ( !safety.IsValid() ) continue;
			var root = safety.GameObject;
			if ( safety.Held || SafeguardBodies.DrivenVehicle( root ) || !Unfrozen( root ) ) continue;
			unfrozen.Add( safety );
			var owner = root.GetComponent<Ownable>( true )?.Owner?.Id ?? Guid.Empty;
			if ( owner == Guid.Empty ) continue;
			if ( !unfrozenByOwner.TryGetValue( owner, out var list ) ) unfrozenByOwner[owner] = list = new List<SafeguardPropSafety>();
			list.Add( safety );
		}

		if ( current.MaxUnfrozenPerPlayer > 0 )
		{
			foreach ( var owner in unfrozenByOwner.Keys )
			{
				var list = unfrozenByOwner[owner];
				var excess = list.Count - current.MaxUnfrozenPerPlayer;
				if ( excess <= 0 ) continue;
				FreezeNewest( list, excess );
				log.Report( $"cap:{owner}", $"froze {excess} of {Name( Connection.Find( owner ) )}'s props: {list.Count} unfrozen (limit {current.MaxUnfrozenPerPlayer})" );
			}
		}

		if ( current.MaxUnfrozenTotal > 0 )
		{
			unfrozen.RemoveAll( x => !x.IsValid() || !Unfrozen( x.GameObject ) );
			var excess = unfrozen.Count - current.MaxUnfrozenTotal;
			if ( excess > 0 )
			{
				FreezeNewest( unfrozen, excess );
				log.Report( "cap:total", $"froze the {excess} newest unfrozen props: {unfrozen.Count} on the server (limit {current.MaxUnfrozenTotal})" );
			}
		}
	}

	private static void FreezeNewest( List<SafeguardPropSafety> list, int count )
	{
		list.Sort( ( a, b ) => b.Order.CompareTo( a.Order ) );
		for ( var i = 0; i < count && i < list.Count; i++ ) SafeguardBodies.Freeze( list[i].GameObject );
	}

	public void LagGuard( List<SafeguardPropSafety> tracked, SafeguardPhysicsRules current )
	{
		var now = RealTime.Now;
		var frameMs = double.IsNaN( lastFrame ) ? 0 : (now - lastFrame) * 1000;
		lastFrame = now;
		if ( current.LagFrameMs <= 0 ) { lagFrames = 0; return; }

		lagFrames = frameMs > current.LagFrameMs ? lagFrames + 1 : 0;
		if ( lagFrames < Math.Max( 1, current.LagFrames ) || sinceLagAction < 10f ) return;
		lagFrames = 0;
		sinceLagAction = 0;

		var acted = 0;
		foreach ( var safety in tracked )
		{
			if ( !safety.IsValid() ) continue;
			var root = safety.GameObject;
			if ( !root.IsValid() || root.IsDestroyed || safety.Held || SafeguardBodies.DrivenVehicle( root ) || !Awake( root ) ) continue;
			acted++;
			if ( current.LagAction == SafeguardLagAction.Remove ) root.Destroy();
			else SafeguardBodies.Freeze( root );
		}
		if ( acted == 0 ) return;
		var verb = current.LagAction == SafeguardLagAction.Remove ? "removed" : "froze";
		Log.Warning( $"[safeguard.physics] lag guard {verb} {acted} moving props after {current.LagFrames} frames over {current.LagFrameMs} ms (last {frameMs:0} ms)." );
	}

	private static bool Unfrozen( GameObject root )
	{
		foreach ( var body in root.Components.GetAll<Rigidbody>( FindMode.EnabledInSelfAndDescendants ) )
			if ( body.MotionEnabled ) return true;
		return false;
	}

	private static bool Awake( GameObject root )
	{
		foreach ( var body in root.Components.GetAll<Rigidbody>( FindMode.EnabledInSelfAndDescendants ) )
			if ( body.MotionEnabled && !body.Sleeping ) return true;
		return false;
	}

	private static string OwnerKey( GameObject root ) => (root.GetComponent<Ownable>( true )?.Owner?.Id ?? Guid.Empty).ToString();
	static string Name( Connection owner ) => owner == null ? "unowned" : owner.DisplayName;
	static string Describe( GameObject root ) => root.Name;
}
