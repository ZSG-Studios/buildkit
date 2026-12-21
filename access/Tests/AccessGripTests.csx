/// <summary>First-person grip timing on isolated native prefab clones, without host action hooks.</summary>
public static class AccessGripTests
{
	// The ordinary runner can verify reset synchronously. The editor harness
	// must call Begin, Advance across actual Play frames, then Cleanup.
	static readonly AccessGripFixture fixture = new();

	public static string Run()
	{
		var first = new AccessGrip();
		var other = new AccessGrip();
		first.Clear();
		first.Clear();
		other.Clear();
		return !first.Ready && first.Blend == 0f && !other.Ready && other.Blend == 0f
			? "" : "fresh and cleared grips must have independent zero state";
	}

	public static string Begin( bool electronic )
	{
		if ( fixture.Root.IsValid() || !Game.IsPlaying || !Networking.IsHost ||
			Game.ActiveScene is null || Game.ActiveScene.Name != "testing_scene" ||
			Connection.Local?.IsHost != true || Connection.All.Count() != 1 )
			return "BLOCKED isolated disposable solo Play required";

		var prefab = GameObject.GetPrefab( electronic ? "access/weapons/hackpad_vm.prefab" : "access/weapons/lockpick_vm.prefab" );
		if ( !prefab.IsValid() ) return "FAIL native grip prefab missing";
		fixture.Root = prefab.Clone( new CloneConfig
		{
			Transform = new Transform( Vector3.Up * 5000f ), StartEnabled = true
		} );
		if ( !fixture.Root.IsValid() ) return "FAIL clone missing";
		fixture.Root.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		fixture.Root.NetworkMode = NetworkMode.Never;
		fixture.Scene = Game.ActiveScene;
		fixture.Electronic = electronic;
		fixture.Grip = new AccessGrip();
		fixture.Other = new AccessGrip();
		fixture.Phase = 0;
		fixture.Started = Time.NowDouble;
		fixture.Previous = 0f;
		fixture.Rose = false;
		fixture.Fell = false;
		foreach ( var child in fixture.Root.GetAllObjects( true ) )
		{
			if ( child.Name == "access_grip_driver" ) fixture.Driver = child.GetComponent<SkinnedModelRenderer>( true );
			if ( child.Name == "access_grip_arms" ) fixture.Arms = child.GetComponent<SkinnedModelRenderer>( true );
			if ( child.Name == "access_grip_item" ) fixture.Item = child.GetComponent<ModelRenderer>( true );
		}
		if ( fixture.Driver.IsValid() )
		{
			fixture.RestPosition = fixture.Driver.LocalPosition;
			fixture.RestRotation = fixture.Driver.LocalRotation;
		}
		return fixture.Driver.IsValid() && fixture.Arms.IsValid() && fixture.Item.IsValid()
			? "WAIT native pose" : "FAIL grip driver, arms, or item unavailable";
	}

	public static string Advance()
	{
		if ( !fixture.Root.IsValid() || fixture.Scene != Game.ActiveScene || Connection.All.Count() != 1 ||
			!Networking.IsHost || !fixture.Driver.IsValid() || !fixture.Arms.IsValid() || !fixture.Item.IsValid() )
			return "BLOCKED grip fixture changed";
		if ( fixture.Phase == 4 ) return "PASS";
		var now = Time.NowDouble;
		var elapsed = now - fixture.Started;
		if ( !double.IsFinite( elapsed ) || elapsed < 0 ) return "FAIL invalid fixture clock";
		var active = fixture.Phase == 1 || fixture.Phase == 3;
		fixture.Grip.Draw( fixture.Driver, fixture.Arms, fixture.Item, fixture.Electronic, active, active ? 50 : 0 );
		var blend = fixture.Grip.Blend;
		if ( !float.IsFinite( blend ) || blend < 0f || blend > 1f ||
			fixture.Other.Blend != 0f || fixture.Other.Ready )
			return "FAIL grip escaped range or changed an independent grip";

		if ( fixture.Phase == 0 )
		{
			if ( elapsed > 2 && !fixture.Grip.Ready ) return "FAIL grip never obtained native pose";
			if ( !fixture.Grip.Ready || elapsed < 0.35 ) return "WAIT rest";
			if ( blend > 0.02f ) return "FAIL rested grip has active blend";
		}
		else if ( fixture.Phase == 1 )
		{
			if ( blend + 0.001f < fixture.Previous ) return "FAIL active blend regressed while held";
			if ( blend > 0.02f && blend < 0.98f ) fixture.Rose = true;
			if ( elapsed < 0.3 ) { fixture.Previous = blend; return "WAIT active"; }
			if ( !fixture.Rose || blend < 0.98f ) return "FAIL active grip did not visibly interpolate and settle";
		}
		else if ( fixture.Phase == 2 )
		{
			if ( blend > fixture.Previous + 0.001f ) return "FAIL release blend increased";
			if ( blend > 0.02f && blend < 0.98f ) fixture.Fell = true;
			if ( elapsed < 0.27 ) { fixture.Previous = blend; return "WAIT relax"; }
			if ( !fixture.Fell || blend > 0.02f ) return "FAIL released grip did not visibly interpolate and settle";
		}
		else
		{
			if ( blend <= 0.02f ) return elapsed < 0.3 ? "WAIT active before clear" : "FAIL no active state to clear";
			fixture.Grip.Clear();
			fixture.Grip.Clear();
			if ( fixture.Grip.Ready || fixture.Grip.Blend != 0f ) return "FAIL immediate clear left active grip state";
			if ( (fixture.Driver.LocalPosition - fixture.RestPosition).Length > 0.01f ||
				(fixture.Driver.LocalRotation.Forward - fixture.RestRotation.Forward).Length > 0.01f ||
				(fixture.Driver.LocalRotation.Up - fixture.RestRotation.Up).Length > 0.01f )
				return "FAIL immediate clear did not restore the native driver pose";
		}
		fixture.Previous = blend;
		fixture.Started = now;
		fixture.Phase++;
		return fixture.Phase == 4 ? "PASS" : "WAIT next phase";
	}

	public static string Cleanup()
	{
		if ( fixture.Root.IsValid() && fixture.Scene != Game.ActiveScene ) return "BLOCKED scene changed";
		fixture.Grip?.Clear();
		fixture.Other?.Clear();
		if ( fixture.Root.IsValid() && !fixture.Root.IsDestroyed ) fixture.Root.DestroyImmediate();
		if ( fixture.Root.IsValid() && !fixture.Root.IsDestroyed ) return "FAIL clone still live";
		fixture.Root = null;
		fixture.Scene = null;
		fixture.Driver = null;
		fixture.Arms = null;
		fixture.Item = null;
		return "CLEAN";
	}
}

public sealed class AccessGripFixture
{
	public Scene Scene;
	public GameObject Root;
	public SkinnedModelRenderer Driver;
	public SkinnedModelRenderer Arms;
	public ModelRenderer Item;
	public AccessGrip Grip;
	public AccessGrip Other;
	public Vector3 RestPosition;
	public Rotation RestRotation;
	public bool Electronic;
	public int Phase;
	public double Started;
	public float Previous;
	public bool Rose;
	public bool Fell;
}
