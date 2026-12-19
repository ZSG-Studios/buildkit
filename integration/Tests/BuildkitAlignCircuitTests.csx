/// <summary>
/// Align moves and turns one prop of a wired Circuit contraption through the tool's host half: the
/// Circuit wire, its link pair and a stock Sandbox wire stay attached and keep carrying values, and the
/// player's undo puts the prop back, one action per undo, with the wires still working.
/// </summary>
public static class BuildkitAlignCircuitTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -8 );
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var holder = new GameObject( player.GameObject, true, "buildkit_test_align_tool" );
		var tool = holder.AddComponent<AlignTool>( false );
		var listenerObject = new GameObject( true, "buildkit_test_align_listener" );
		var listener = listenerObject.AddComponent<BuildkitTestListener>();
		try
		{
			var add = rig.Circuit( "gate.add", Vector3.Zero, "bk_align_add" );
			var negate = rig.Circuit( "gate.negate", new Vector3( 60f, 0f, 0f ), "bk_align_negate" );
			var light = rig.Prop( new Vector3( 120f, 0f, 0f ), "bk_align_light" ).AddComponent<PointLightEntity>();
			var greater = (CircuitGreaterGate)rig.Circuit( "gate.greater", new Vector3( 60f, 60f, 0f ), "bk_align_greater" );
			check.Equal( null, rig.Wire( add, "Out", negate, "A" ), "add wires into negate" );
			check.Equal( null, rig.Wire( add, "Out", greater, "A" ), "add wires into greater" );
			BuildkitRig.StockWire( greater, greater.Out, "Out", light, "On" );
			light.On = false;

			var wire = negate.WireInto( "A" );
			var targetLink = wire.Link;
			var sourceLink = targetLink.Components.Get<ManualLink>( FindMode.EverythingInSelf ).Body;
			var start = negate.GameObject.WorldTransform;

			// Move negate's prop 200 units along y: point on it to a point in the world.
			var set = tool.Constructs;
			set.Clear();
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, negate.GameObject, negate.GameObject.WorldPosition, Vector3.Zero ) );
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, null, negate.GameObject.WorldPosition + new Vector3( 0f, 200f, 0f ), Vector3.Zero ) );
			var move = new AlignActionRequest { Mode = AlignActionMode.MoveToPoint, Target = negate.GameObject, Constructs = set };
			check.Equal( null, tool.RunAction( rig.Caller, move ), "the move is allowed" );
			check.Near( start.Position + new Vector3( 0f, 200f, 0f ), negate.GameObject.WorldPosition, 0.01f, "negate's prop moved" );
			var moved = negate.GameObject.WorldTransform;

			// Turn it 90 degrees about a vertical line through its centre.
			set.Clear();
			set.Add( AlignConstruct.Create( AlignConstructKind.Line, AlignPickMode.HitPosition, null, negate.GameObject.WorldPosition, Vector3.Up ) );
			var turn = new AlignActionRequest { Mode = AlignActionMode.RotateAroundLine, Target = negate.GameObject, Constructs = set, RotateAngle = 90f };
			check.Equal( null, tool.RunAction( rig.Caller, turn ), "the turn is allowed" );
			check.Near( 90f, Rotation.Difference( moved.Rotation, negate.GameObject.WorldRotation ).Angle(), 0.1f, "negate's prop turned 90 degrees" );

			// The wires came along: same wire, same link pair, still under each root, still carrying values.
			check.True( negate.WireInto( "A" ) == wire && wire.IsLive && wire.Source == add, "the Circuit wire survives the move" );
			check.True( targetLink.IsValid() && targetLink.Root == negate.GameObject, "its link stays on the moved prop" );
			check.True( sourceLink.IsValid() && sourceLink.Root == add.GameObject, "its other end stays on the source" );
			check.True( targetLink.Components.Get<ManualLink>( FindMode.EverythingInSelf )?.Body == sourceLink, "the pair still points at each other" );
			BuildkitRig.Feed( add, "A", CircuitValue.Of( 4.0 ) );
			check.Equal( -4.0, BuildkitRig.Number( negate ), "values flow to the moved prop" );
			check.True( light.On, "the stock wire still drives the light" );

			// Move the stock light's prop too, then undo everything: one undo per action, newest first.
			set.Clear();
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, light.GameObject, light.GameObject.WorldPosition, Vector3.Zero ) );
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, null, light.GameObject.WorldPosition + Vector3.Up * 100f, Vector3.Zero ) );
			var lightStart = light.GameObject.WorldPosition;
			check.Equal( null, tool.RunAction( rig.Caller, new AlignActionRequest { Mode = AlignActionMode.MoveToPoint, Target = light.GameObject, Constructs = set } ), "the light's prop moves" );

			var undos = listener.Undos;
			Player.RunUndo( rig.Caller );
			check.Equal( undos + 1, listener.Undos, "one undo ran" );
			check.Equal( "#align.undo.move", listener.UndoName, "it is Align's move entry" );
			check.Near( lightStart, light.GameObject.WorldPosition, 0.01f, "the light's prop is back" );
			check.Near( moved.Position, negate.GameObject.WorldPosition, 0.01f, "the earlier actions stay" );

			Player.RunUndo( rig.Caller );
			check.Near( 0f, Rotation.Difference( moved.Rotation, negate.GameObject.WorldRotation ).Angle(), 0.1f, "the next undo takes the turn back" );
			Player.RunUndo( rig.Caller );
			check.Near( start.Position, negate.GameObject.WorldPosition, 0.01f, "the last undo puts negate's prop back" );
			check.Equal( undos + 3, listener.Undos, "three undos for three actions" );

			check.True( add.IsValid() && negate.IsValid() && light.IsValid(), "undoing a move removes no prop" );
			check.True( negate.WireInto( "A" ) == wire && wire.IsLive && targetLink.IsValid() && sourceLink.IsValid(), "the wire and its link pair survive the undos" );
			BuildkitRig.Feed( add, "A", CircuitValue.Of( -1.0 ) );
			check.Equal( 1.0, BuildkitRig.Number( negate ), "values still flow after the undos" );
			check.True( !light.On, "and the stock wire still follows" );
		}
		finally
		{
			holder.DestroyImmediate();
			listenerObject.DestroyImmediate();
			rig.Clean();
		}

		return check.Result();
	}
}
