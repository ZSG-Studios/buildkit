/// <summary>
/// The host places, welds, updates and refuses: limits, characters, rate, ownership veto and the
/// game item list, with reason codes.
/// </summary>
public static class SignHostTests
{
	public static string Run()
	{
		var check = new SignCheck();
		SignFixture.Reset();
		var me = Connection.Local;
		var prop = SignFixture.Prop( SignFixture.Origin() );
		var made = new List<GameObject>();
		System.Action release = null;
		var guard = SignBuildGuard.Current();

		try
		{
			SignServerHost.Policy().MaxRequestsPerSecond = 0;
			var placed = SignServerHost.Place( SignFixture.Request( prop, SignFixture.Design( "Sign" ) ) );
			check.True( placed.Ok(), "placed: " + placed.Reason );
			if ( !placed.Ok() ) return check.Result();
			made.Add( placed.Screen );

			var screen = placed.Screen.GetComponent<SignScreen>();
			check.Equal( "Sign", screen.Current().Lines[0].Text, "the screen has the design" );
			check.True( placed.Screen.GetComponent<Ownable>()?.Owner == me, "owned by the caller" );
			check.True( placed.Screen.Tags.Has( "removable" ), "removable" );
			check.True( placed.Screen.GetComponent<BoxCollider>().Scale.y > 4f, "has a collider sized to the text" );
			var joint = placed.Screen.GetComponentInChildren<FixedJoint>();
			check.True( joint.IsValid() && joint.Body == prop, "welded to the prop" );
			check.True( placed.Screen.GetComponent<Rigidbody>().MotionEnabled, "a welded screen moves with it" );
			check.Near( prop.WorldPosition.x + Model.Cube.Bounds.Maxs.x + SignLayout.SurfaceGap, placed.Screen.WorldPosition.x, 0.01f, "at the hit point" );

			var edit = SignServerHost.Update( SignFixture.Request( placed.Screen, SignFixture.Design( "New" ) ) );
			check.True( edit.Ok(), "updated: " + edit.Reason );
			check.Equal( "New", screen.Current().Lines[0].Text, "the new text" );
			check.Equal( "sign.refuse.no_screen", SignServerHost.Update( SignFixture.Request( prop, SignFixture.Design( "x" ) ) ).Reason, "not a screen" );

			// The host chose the address, then a mark a guest left stays until the address changes. A guest itself needs a second connection.
			var addressed = SignFixture.Design( "{web}" );
			addressed.Web = "https://example.com/a";
			SignServerHost.Update( SignFixture.Request( placed.Screen, addressed ) );
			check.True( !screen.WebByGuest, "the host chose the address" );
			screen.WebByGuest = true;
			SignServerHost.Update( SignFixture.Request( placed.Screen, addressed ) );
			check.True( screen.WebByGuest, "the same address keeps who chose it" );
			addressed.Web = "https://example.com/b";
			SignServerHost.Update( SignFixture.Request( placed.Screen, addressed ) );
			check.True( !screen.WebByGuest, "a new address is the host's" );

			check.Equal( "sign.refuse.empty", SignServerHost.Place( SignFixture.Request( prop, SignFixture.Design( "  " ) ) ).Reason, "nothing written" );
			var broken = SignFixture.Request( prop, null );
			broken.Design = "nonsense";
			check.Equal( "sign.refuse.empty", SignServerHost.Place( broken ).Reason, "not a design" );
			check.Equal( "sign.refuse.no_target", SignServerHost.Place( SignFixture.Request( null, SignFixture.Design( "x" ) ) ).Reason, "no target" );
			var nan = SignFixture.Request( prop, SignFixture.Design( "x" ) );
			nan.Position = new Vector3( float.NaN, 0, 0 );
			check.Equal( "sign.refuse.no_target", SignServerHost.Place( nan ).Reason, "NaN point" );
			var air = SignFixture.Request( prop, SignFixture.Design( "x" ) );
			air.Position += Vector3.Up * 100f;
			check.Equal( "sign.refuse.no_target", SignServerHost.Place( air ).Reason, "a point off the target" );
			check.Equal( "sign.refuse.no_target", SignServerHost.Place( SignFixture.Request( placed.Screen, SignFixture.Design( "x" ) ) ).Reason, "onto a screen" );

			SignServerHost.Policy().MaxCharsPerLine = 4;
			check.Equal( "sign.refuse.too_long", SignServerHost.Place( SignFixture.Request( prop, SignFixture.Design( "abcde" ) ) ).Reason, "characters" );
			SignServerHost.Policy().MaxCharsPerLine = 128;

			SignServerHost.Policy().MaxScreensPerPlayer = SignServerHost.CountFor( me.Id );
			check.Equal( "sign.refuse.limit", SignServerHost.Place( SignFixture.Request( prop, SignFixture.Design( "x" ) ) ).Reason, "screen limit" );
			SignServerHost.Policy().MaxScreensPerPlayer = 40;
			SignServerHost.Policy().MaxScreensServer = SignServerHost.All().Count;
			check.Equal( "sign.refuse.server_total", SignServerHost.Place( SignFixture.Request( prop, SignFixture.Design( "x" ) ) ).Reason, "server limit" );
			SignServerHost.Policy().MaxScreensServer = 0;

			SignBuildGuard.Install( ( Connection caller, GameObject target, bool duplicate ) => false );
			check.Equal( "sign.refuse.not_yours", SignServerHost.Place( SignFixture.Request( prop, SignFixture.Design( "x" ) ) ).Reason, "veto on place" );
			check.Equal( "sign.refuse.not_yours", SignServerHost.Update( SignFixture.Request( placed.Screen, SignFixture.Design( "x" ) ) ).Reason, "veto on update" );
			SignBuildGuard.Install( guard );

			release = SignGameItems.Restrict( new[] { "sign" } );
			check.Equal( "sign.refuse.unavailable", SignServerHost.Place( SignFixture.Request( prop, SignFixture.Design( "x" ) ) ).Reason, "game item excluded" );
			release();
			release = null;

			SignRate.Clear();
			SignServerHost.Policy().MaxRequestsPerSecond = 2;
			SignServerHost.Update( SignFixture.Request( prop, SignFixture.Design( "x" ) ) );
			SignServerHost.Update( SignFixture.Request( prop, SignFixture.Design( "x" ) ) );
			check.Equal( "sign.refuse.rate", SignServerHost.Update( SignFixture.Request( prop, SignFixture.Design( "x" ) ) ).Reason, "rate" );

			var free = SignServerHost.Spawn( me, SignFixture.Design( "wall" ), new Transform( SignFixture.Origin() + Vector3.Up * 200f ), null );
			made.Add( free );
			check.True( !free.GetComponent<Rigidbody>().MotionEnabled, "a screen on the map is frozen" );
			check.True( !free.GetComponentInChildren<FixedJoint>().IsValid(), "and not welded" );
		}
		finally
		{
			release?.Invoke();
			SignBuildGuard.Install( guard );
			SignFixture.Reset();
			foreach ( var go in made ) SignFixture.Destroy( go );
			SignFixture.Destroy( prop );
		}
		return check.Result();
	}
}
