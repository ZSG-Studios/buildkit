/// <summary>An unregistered third-party producer which never creates a ManualLink.</summary>
public sealed class CircuitPodUnknownSource : Component
{
	[Property, Hide, SignalOutput.Bool] public SignalOutput Extra { get; set; } = new();
}

public static class CircuitPodGraphTests
{
	static SignalConnection Connect( CircuitPodController pod, string name, SignalOutput output, GameObject target )
	{
		var light = target.AddComponent<PointLightEntity>();
		var a = new GameObject( pod.GameObject, true, "link" ).AddComponent<ManualLink>();
		var b = new GameObject( target, true, "link" ).AddComponent<ManualLink>();
		a.Body = b.GameObject;
		b.Body = a.GameObject;
		foreach ( var link in new[] { a, b } )
		{
			link.SignalSource = pod;
			link.SignalOutputId = name;
			link.SignalTarget = light;
			link.SignalInputId = "On";
		}
		var row = new SignalConnection { Target = light, Input = "On" };
		output.Connections.Add( row );
		return row;
	}

	static CircuitPodGraph Read( Scene scene )
	{
		var graph = new CircuitPodGraph();
		graph.Read( scene );
		return graph;
	}

	public static string Run()
	{
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		try
		{
			var pod = (CircuitPodController)rig.Spawn( "input.pod" );
			var first = Connect( pod, "Driving", pod.Driving, rig.Object( "pod_first" ) );
			var sibling = Connect( pod, "Forward", pod.Forward, rig.Object( "pod_sibling" ) );
			var outside = rig.Object( "pod_outside" );
			outside.Enabled = false;
			var stock = outside.AddComponent<ButtonEntity>();
			var extra = new SignalConnection { Target = first.Target, Input = "On" };
			var initial = Read( pod.Scene );
			check.True( initial.Sole( first ) && initial.Sole( sibling ), "two independent lights before competitor " + initial.Refusal );
			stock.Pressed.Connections.Add( extra );
			var inactive = Read( pod.Scene );
			check.True( !stock.Active && !inactive.Sole( first ) && inactive.Sole( sibling ), "inactive stock root only blocks its target" );
			stock.Enabled = false;
			outside.Enabled = true;
			var disabled = Read( pod.Scene );
			check.True( !stock.Active && !disabled.Sole( first ) && disabled.Sole( sibling ), "disabled stock component only blocks its target" );
			stock.Pressed.Connections.Clear();
			check.True( Read( pod.Scene ).Sole( first ), "unstamped competitor gone" );

			// A Circuit wire to a Sandbox light goes through a bridge, which competes for the light like any producer.
			var gate = rig.Spawn( "gate.not" );
			var bridge = gate.GameObject.AddComponent<CircuitWireBridge>();
			bridge.Bind( gate, "Out", CircuitType.Bool );
			gate.GameObject.AddComponent<CircuitWireReceiver>().Bind( gate, "A" );
			bridge.Out.Connections.Add( new SignalConnection { Target = first.Target, Input = "Toggle" } );
			var bridged = Read( pod.Scene );
			check.True( bridged.Refusal is null && !bridged.Sole( first ) && bridged.Sole( sibling ),
				"a bridge only blocks its own light, and a receiver nothing: " + bridged.Refusal );
			bridge.Out.Connections.Clear();
			check.True( Read( pod.Scene ).Sole( first ), "the bridge let go" );

			// A weld, rope or other stock constraint anywhere in the scene is not a producer.
			var joined = new GameObject( outside, true, "constraint" );
			joined.AddComponent<FixedJoint>();
			joined.AddComponent<BallJoint>();
			joined.AddComponent<HingeJoint>();
			joined.AddComponent<SliderJoint>();
			joined.AddComponent<SpringJoint>();
			joined.AddComponent<PhysicsFilter>();
			joined.AddComponent<PhysicalProperties>();
			joined.AddComponent<VerletRope>();
			joined.AddComponent<ParticleConeEmitter>( false ); // enabled, it warns that it has no effect
			joined.AddComponent<TemporaryEffect>().Enabled = false;
			// A map, and a part marked NotSaved, which saving gives no name for.
			joined.AddComponent<MapInstance>( false );
			joined.AddComponent<MapCollider>( false ).Flags |= ComponentFlags.NotSaved;
			var welded = Read( pod.Scene );
			check.True( welded.Refusal is null && welded.Sole( first ), "stock constraints are passive: " + welded.Refusal );

			// A matching object name must never exempt an unknown producer from the graph.
			outside.Enabled = false;
			outside.Name = "Safeguard";
			var other = outside.AddComponent<CircuitPodUnknownSource>();
			other.Extra.Connections.Add( extra );
			other.Flags |= ComponentFlags.NotSaved;
			var unknown = Read( pod.Scene );
			check.True( unknown.Refusal == "Safeguard/CircuitPodUnknownSource", "unknown producer on a Safeguard-named root vetoes by type: " + unknown.Refusal );
			check.True( !unknown.Sole( first ) && !unknown.Sole( sibling ), "incomplete graph vetoes every release" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
