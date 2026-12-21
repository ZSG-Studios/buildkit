namespace Buildkit.Safeguard;

// Throw limit and physics guards (host). Freezing sets Rigidbody.MotionEnabled = false, the same as the physgun freeze.
public sealed partial class SafeguardPhysics
{
	private readonly Dictionary<Guid, List<SafeguardProp>> unfrozenByOwner = new();
	private readonly List<SafeguardProp> unfrozen = new();
	private RealTimeSince sinceGuard = 10, sinceSpamWindow, sinceLagAction = 60;
	private double lastFrame = double.NaN;
	private int lagFrames;

	/// <summary>Host: slow (or freeze) a prop a player let go of, threw or punted, for as long as Sandbox counts it as thrown.</summary>
	private void LimitThrow( SafeguardProp safety, SafeguardPhysicsRules current )
	{
		if ( safety.Held ) return;
		var root = safety.GameObject;
		if ( DamageBlame.GetThrownVelocity( root ) is null || DrivenVehicle( root ) ) return;

		var max = (float)current.MaxThrowSpeed;
		var speed = Speed( root );
		if ( speed <= max ) return;

		if ( current.FreezeThrowAbove > 0 && speed > current.FreezeThrowAbove )
		{
			Freeze( root );
			Report( $"throw:{OwnerKey( root )}", $"froze {Describe( root )}: thrown at {speed:0} u/s (limit {current.FreezeThrowAbove})" );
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

	private void Guard( SafeguardPhysicsRules current )
	{
		if ( sinceSpamWindow >= 1f ) SpamGuard( current );
		if ( sinceGuard < 0.5f ) return;
		sinceGuard = 0;
		BrokenGuard();
		UnfrozenGuard( current );
	}

	/// <summary>
	/// Crash guard: a player-made prop whose position or motion is no longer a finite number (an exploded constraint, a
	/// degenerate shape) is removed before it can poison the physics step for everyone.
	/// </summary>
	private void BrokenGuard()
	{
		foreach ( var safety in tracked )
		{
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

	private void SpamGuard( SafeguardPhysicsRules current )
	{
		var window = Math.Max( 1f, (float)sinceSpamWindow );
		sinceSpamWindow = 0;
		foreach ( var safety in tracked )
		{
			var rate = safety.Collisions / window;
			safety.Collisions = 0;
			if ( current.CollisionSpamPerSecond <= 0 || rate <= current.CollisionSpamPerSecond ) continue;
			var root = safety.GameObject;
			if ( DrivenVehicle( root ) || !Unfrozen( root ) ) continue;
			Freeze( root );
			Report( $"spam:{OwnerKey( root )}", $"froze {Describe( root )}: {rate:0} collisions a second (limit {current.CollisionSpamPerSecond})" );
		}
	}

	private void UnfrozenGuard( SafeguardPhysicsRules current )
	{
		unfrozenByOwner.Clear();
		unfrozen.Clear();
		foreach ( var safety in tracked )
		{
			var root = safety.GameObject;
			if ( safety.Held || DrivenVehicle( root ) || !Unfrozen( root ) ) continue;
			unfrozen.Add( safety );
			var owner = root.Components.Get<Ownable>()?.Owner?.Id ?? Guid.Empty;
			if ( owner == Guid.Empty ) continue;
			if ( !unfrozenByOwner.TryGetValue( owner, out var list ) ) unfrozenByOwner[owner] = list = new List<SafeguardProp>();
			list.Add( safety );
		}

		if ( current.MaxUnfrozenPerPlayer > 0 )
		{
			foreach ( var (owner, list) in unfrozenByOwner )
			{
				var excess = list.Count - current.MaxUnfrozenPerPlayer;
				if ( excess <= 0 ) continue;
				FreezeNewest( list, excess );
				Report( $"cap:{owner}", $"froze {excess} of {Name( Connection.Find( owner ) )}'s props: {list.Count} unfrozen (limit {current.MaxUnfrozenPerPlayer})" );
			}
		}

		if ( current.MaxUnfrozenTotal > 0 )
		{
			unfrozen.RemoveAll( x => !x.IsValid() || !Unfrozen( x.GameObject ) );
			var excess = unfrozen.Count - current.MaxUnfrozenTotal;
			if ( excess > 0 )
			{
				FreezeNewest( unfrozen, excess );
				Report( "cap:total", $"froze the {excess} newest unfrozen props: {unfrozen.Count} on the server (limit {current.MaxUnfrozenTotal})" );
			}
		}
	}

	private static void FreezeNewest( List<SafeguardProp> list, int count )
	{
		list.Sort( ( a, b ) => b.Order.CompareTo( a.Order ) );
		for ( var i = 0; i < count && i < list.Count; i++ ) Freeze( list[i].GameObject );
	}

	private void LagGuard( SafeguardPhysicsRules current )
	{
		var now = RealTime.NowDouble;
		var frameMs = double.IsNaN( lastFrame ) ? 0 : (now - lastFrame) * 1000;
		lastFrame = now;
		if ( current.LagFrameMs <= 0 ) { lagFrames = 0; return; }

		lagFrames = frameMs > current.LagFrameMs ? lagFrames + 1 : 0;
		if ( lagFrames < Math.Max( 1, current.LagFrames ) || sinceLagAction < 10f ) return;
		lagFrames = 0;
		sinceLagAction = 0;

		var acted = 0;
		var byOwner = new Dictionary<string, int>();
		foreach ( var safety in tracked )
		{
			var root = safety.GameObject;
			if ( !root.IsValid() || safety.Held || DrivenVehicle( root ) || !Awake( root ) ) continue;
			var who = Name( root.Components.Get<Ownable>()?.Owner );
			byOwner[who] = byOwner.GetValueOrDefault( who ) + 1;
			acted++;
			if ( current.LagAction == SafeguardLagAction.Remove ) root.Destroy();
			else Freeze( root );
		}
		if ( acted == 0 ) return;
		var verb = current.LagAction == SafeguardLagAction.Remove ? "removed" : "froze";
		var owners = string.Join( ", ", byOwner.OrderByDescending( x => x.Value ).Take( 5 ).Select( x => $"{x.Key}: {x.Value}" ) );
		Log.Warning( $"[safeguard.physics] lag guard {verb} {acted} moving props after {current.LagFrames} frames over {current.LagFrameMs} ms (last {frameMs:0} ms). By owner: {owners}" );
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

	internal static void Freeze( GameObject root )
	{
		if ( !root.IsValid() ) return;
		foreach ( var body in root.Components.GetAll<Rigidbody>( FindMode.EnabledInSelfAndDescendants ) )
		{
			if ( !body.MotionEnabled ) continue;
			body.Velocity = Vector3.Zero;
			body.AngularVelocity = Vector3.Zero;
			body.MotionEnabled = false;
		}
	}

	private static string OwnerKey( GameObject root ) => (root.Components.Get<Ownable>()?.Owner?.Id ?? Guid.Empty).ToString();

	private static string Describe( GameObject root ) => $"{root.Name} owned by {Name( root.Components.Get<Ownable>()?.Owner )}";

	private void Report( string key, string message )
	{
		if ( RateLimit( key, 5f ) ) Log.Info( $"[safeguard.physics] {message}" );
	}
}
