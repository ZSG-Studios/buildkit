using Sandbox.UI;

/// <summary>
/// A build of 500 wired parts with the Wire sheet open on a hub, then 20 more wires from it, one a frame. Logs the
/// longest time of each part of the work, and checks that one connect rebuilds the sheet once, not again and again.
/// </summary>
public static class CircuitConnectHitchTests
{
	const int Parts = 500;
	const int Fed = 40;
	const int More = 20;
	const int Joints = 200;
	// A freeze a player notices whatever the PC. The logged numbers are what to compare.
	const double Freeze = 250;

	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		if ( !scene.Camera.IsValid() ) return "A playing camera is required";
		var policy = CircuitPolicy.Current();
		var rig = new CircuitTestRig();
		var body = new Panel();
		try
		{
			CircuitLimits.Reset();
			policy.LinksPerSecond = 0;
			policy.MaxWiresPerPlayer = 0;
			policy.MaxComponentsPerPlayer = 100000;

			var origin = scene.Camera.WorldPosition + Vector3.Up * 500;
			var hub = rig.Spawn( "input.constant", origin );
			var gates = new List<CircuitComponent>();
			for ( var i = 1; i < Parts; i++ )
			{
				var gate = rig.Spawn( "gate.add", origin + new Vector3( i % 25 * 20, i / 25 * 20, 0 ) );
				var from = i <= Fed ? hub : gates[i - 1 - Fed];
				var refused = Link( from, gate, "A" );
				if ( refused is not null ) return $"wire {i} was refused: {refused}";
				gates.Add( gate );
			}

			var holder = rig.Object( "connect_hitch_tool" );
			holder.Enabled = false;
			var tool = holder.AddComponent<CircuitWireTool>( false );
			tool.Aim( new ToolMode.SelectionPoint { GameObject = hub.GameObject, LocalTransform = new Transform() } );
			var pane = new CircuitWireToolSheet( tool );
			body.AddChild( pane );
			var lines = CircuitWireScene.Ensure( scene );
			for ( var i = 0; i < 100; i++ )
			{
				CircuitSystem.Step( 0.02f );
				lines.DrawThin();
				lines.DrawCables();
			}
			pane.Tick();
			check.Equal( Fed, Rows( pane ), "the sheet lists the hub's wires" );

			var link = new CircuitHitchStage( "link" );
			var step = new CircuitHitchStage( "host step" );
			var sheet = new CircuitHitchStage( "sheet" );
			var thin = new CircuitHitchStage( "lines" );
			var cables = new CircuitHitchStage( "cables" );
			var frame = new CircuitHitchStage( "whole frame" );
			var again = 0;
			for ( var i = 0; i < More; i++ )
			{
				var start = CircuitClock.Now();
				var at = start;
				var refused = Link( hub, gates[i], "B" );
				at = link.Add( at );
				CircuitSystem.Step( 0.02f );
				at = step.Add( at );
				pane.Tick();
				at = sheet.Add( at );
				lines.DrawThin();
				at = thin.Add( at );
				lines.DrawCables();
				cables.Add( at );
				frame.Add( start );
				if ( refused is not null ) return $"new wire {i} was refused: {refused}";

				// Nothing changed since: the sheet must keep what it just made.
				var first = pane.Children.FirstOrDefault();
				CircuitSystem.Step( 0.02f );
				pane.Tick();
				if ( first is null || pane.Children.FirstOrDefault() != first ) again++;
			}

			check.Equal( Fed + More, Rows( pane ), "the sheet lists every new wire" );
			check.Equal( 0, again, "connects after which the sheet was built once more with nothing changed" );
			var stages = new[] { link, step, sheet, thin, cables, frame };
			Log.Info( $"[connect hitch] {Parts} parts, {More} more wires, longest and average ms: " +
				string.Join( ", ", stages.Select( x => $"{x.Name} {x.Worst:0.00}/{x.Total / More:0.00}" ) ) );
			check.True( frame.Worst < Freeze, $"no connect freezes the game: longest frame {frame.Worst:0.0} ms" );
			Jointed( check, rig, origin + Vector3.Up * 500 );
			PinWalk( check, rig, origin + Vector3.Up * 1000 );
		}
		finally
		{
			body.Delete( true );
			rig.Dispose();
			policy.Reset();
			CircuitLimits.Reset();
		}

		return check.Result();
	}

	// A part with 200 joints to one large object is wired to a part that stands free.
	static void Jointed( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var large = rig.Object( "connect_hitch_large", at );
		large.AddComponent<BoxCollider>().Scale = new Vector3( 100, 100, 10 );
		large.AddComponent<Rigidbody>().MotionEnabled = false;
		for ( var i = 0; i < 250; i++ ) new GameObject( large, true, "connect_hitch_piece" );
		var held = rig.Spawn( "gate.add", at );
		for ( var i = 0; i < Joints; i++ )
		{
			var joint = held.GameObject.AddComponent<FixedJoint>();
			joint.Body = large;
			joint.EnableCollision = false;
		}
		var free = rig.Spawn( "gate.add", at + Vector3.Up * 50 );
		CircuitSystem.Step( 0.02f );
		check.Equal( Joints, held.GameObject.Components.GetAll<Joint>( FindMode.EverythingInSelf ).Count( x => x.Active && !x.IsBroken ), "the joints hold" );
		check.True( CircuitGrouping.JointGrouped( held.GameObject, large ), "and join the part to the large object" );

		// The sweep may have used this tick's checks, and then the connect would skip the joints.
		CircuitSystem.State().GroupChecks = 0;
		var link = new CircuitHitchStage( "link" );
		var start = CircuitClock.Now();
		var refused = Link( held, free, "A" );
		link.Add( start );
		check.Equal( null, refused, "the jointed part is wired" );
		check.True( CircuitGrouping.HasPair( held.GameObject, free.GameObject, null ), "its joints were looked at and a pair was made" );
		Log.Info( $"[connect hitch] {Joints} joints to one object of 251: link {link.Worst:0.00} ms" );
		check.True( link.Worst < Freeze, $"a part with many joints connects without a freeze: {link.Worst:0.0} ms" );
	}

	// Wiring into what feeds a PIN looks at every live part: once a connect, and how long that takes at 2000 parts.
	static void PinWalk( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var state = CircuitSystem.State();
		var pad = rig.Spawn( "input.keypad", at );
		var join = rig.Spawn( "gate.string_concat", at );
		while ( state.Live.Count < 2000 )
		{
			var before = state.Live.Count;
			rig.Spawn( "gate.add", at );
			if ( state.Live.Count > before ) continue;
			check.True( false, "a spawned part is live" );
			return;
		}
		CircuitSystem.Step( 0.02f );
		var walks = state.PinWalks;
		check.Equal( null, CircuitWiring.Link( new CircuitLinkRequest
			{ Caller = Connection.Local, Source = join, Output = "Out", Target = pad, Input = "PIN" } ).Reason, "wired into the PIN" );
		CircuitSystem.Step( 0.02f );
		check.Equal( 1, state.PinWalks - walks, "one walk for one connect" );
		check.True( join.FeedsPin, "which marks what feeds the PIN" );

		var walk = new CircuitHitchStage( "PIN walk" );
		for ( var i = 0; i < 20; i++ )
		{
			state.PinStale = true;
			var start = CircuitClock.Now();
			CircuitPinFeeds.Mark();
			walk.Add( start );
		}
		Log.Info( $"[connect hitch] PIN walk over {state.Live.Count} parts: longest {walk.Worst:0.000}, average {walk.Total / 20:0.000} ms" );
	}

	static string Link( CircuitComponent source, CircuitComponent target, string input ) => CircuitWiring.Link( new CircuitLinkRequest
	{
		Caller = Connection.Local, Source = source, Output = "Out", Target = target, Input = input, WirePaint = 3
	} ).Reason;

	static int Rows( Panel pane ) => pane.Descendants.Count( x => x.HasClass( "wire-endpoint" ) );
}

public sealed class CircuitHitchStage
{
	public readonly string Name;
	public double Worst;
	public double Total;

	public CircuitHitchStage( string name ) => Name = name;

	/// <summary>Counts the time since <paramref name="start"/> and returns the time now.</summary>
	public double Add( double start )
	{
		var now = CircuitClock.Now();
		Worst = Math.Max( Worst, now - start );
		Total += now - start;
		return now;
	}
}
