/// <summary>
/// The host spawner: refusals, what a placed component is made of, frozen in the world or welded to a prop.
/// </summary>
public static class CircuitSpawnerTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var surface = new Transform( new Vector3( 0, 0, 100 ), Rotation.LookAt( Vector3.Up ) );

			check.Equal( "circuit.refuse.unavailable", Spawn( null, "gate.add", surface, null ).Reason, "needs a caller" );
			check.Equal( "circuit.refuse.unknown_component", Spawn( Connection.Local, "gate.nope", surface, null ).Reason, "unknown entry" );
			var nowhere = new Transform( new Vector3( float.NaN, 0, 0 ) );
			check.Equal( "circuit.refuse.no_surface", Spawn( Connection.Local, "gate.add", nowhere, null ).Reason, "needs a real position" );

			var frozen = Spawn( Connection.Local, "gate.add", surface, null );
			check.True( frozen.Ok, "spawns" );
			var go = rig.Keep( frozen.Object );
			check.True( !go.Enabled, "spawned disabled, for the tool to configure before it starts" );
			check.True( go.Tags.Has( "removable" ), "removable" );
			check.True( go.Components.Get<ModelRenderer>( FindMode.EverythingInSelf ) is not null, "has a model" );
			check.True( go.Components.Get<BoxCollider>( FindMode.EverythingInSelf ) is not null, "has a collider" );
			var add = go.Components.Get<CircuitAddGate>( FindMode.EverythingInSelf );
			check.True( add is not null, "has the component" );
			check.Equal( "gate.add", add?.CatalogId, "remembers its catalogue id" );
			check.True( go.WorldPosition.z > 100, "sits on the surface, not inside it" );
			var look = CircuitLooks.Find( "gate.add" );
			check.Near( look.Size.y, go.WorldScale.x * look.Model().Bounds.Size.x, 0.001f, "the gate has its catalogue depth" );
			var body = go.Components.Get<Rigidbody>( FindMode.EverythingInSelf );
			check.True( body is not null && !body.MotionEnabled, "frozen when not welded" );
			check.True( go.Components.Get<FixedJoint>( FindMode.EverythingInSelf ) is null, "no weld on the world" );

			go.Enabled = true;
			check.True( CircuitSystem.State().Live.Contains( add ), "enabled, it joins the system" );

			var prop = rig.Object( "circuit_test_prop", new Vector3( 0, 200, 0 ) );
			prop.AddComponent<Rigidbody>();
			var welded = Spawn( Connection.Local, "gate.timer", new Transform( new Vector3( 0, 200, 20 ), Rotation.LookAt( Vector3.Up ) ), prop );
			var weldedGo = rig.Keep( welded.Object );
			var joint = weldedGo?.Components.Get<FixedJoint>( FindMode.EverythingInSelf );
			check.True( joint is not null && joint.Body == prop, "welded to the prop it was placed on" );
			check.True( weldedGo?.Components.Get<Rigidbody>( FindMode.EverythingInSelf )?.MotionEnabled == true, "a welded component moves with its prop" );
			check.True( weldedGo?.Components.Get<CircuitTimerGate>( FindMode.EverythingInSelf ) is not null, "any catalogue entry spawns" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	static CircuitHostResult Spawn( Connection caller, string entry, Transform surface, GameObject weldTo )
	{
		return CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = caller, Entry = entry, Surface = surface, WeldTo = weldTo } );
	}
}
