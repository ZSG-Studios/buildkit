// The panel the player is on stays on its device: a nearer device behind the cards, the tool
// menu, and the keep, next and close keys.
public static class CircuitWirePanelFocusTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var player = Player.FindLocalPlayer();
			var eye = player.EyeTransform;
			var ray = eye.ForwardRay;
			var tool = rig.Object( "wire_focus" ).AddComponent<CircuitWireTool>( false );
			tool.AutoOpen = true;
			var first = rig.Spawn( "gate.add", ray.Project( 96 ) );
			first.GameObject.AddComponent<BoxCollider>().Scale = new Vector3( 3, 3, 3 );
			tool.AimVisibleBody( player, ray );
			check.True( tool.Aimed == first, "panel opens on the first device" );

			var cards = new List<CircuitPortMarker>();
			CircuitPortPick.BuildCards( first, cards );
			var layout = new CircuitPortCardLayout();
			layout.Place( cards, CircuitWireDrawer.Center( first.GameObject ), 25f, eye.Position, Game.ActiveScene.Camera.WorldRotation.Up );
			var port = cards.First( x => x.Port.Id == "Out" );
			var onCard = new Ray( eye.Position, (port.Position - eye.Position).Normal );
			var other = rig.Spawn( "gate.negate", onCard.Project( 40 ) );
			other.GameObject.AddComponent<BoxCollider>().Scale = new Vector3( 3, 3, 3 );
			var trace = Game.ActiveScene.Trace.Ray( eye.Position, onCard.Project( 96 ) ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
			check.True( trace.GameObject == other.GameObject, "the card ray hits a nearer device" );
			tool.AimVisibleBody( player, onCard );
			check.True( tool.Aimed == first && tool.AimedPort == port.Port, "the open panel keeps a nearer device behind it" );

			var onOther = new Ray( eye.Position, (other.WorldPosition - eye.Position).Normal );
			tool.PanelKey( CircuitWireKeys.Next, player, onCard );
			check.True( tool.Aimed == other, "next moves to the other device" );
			tool.PanelKey( CircuitWireKeys.Keep, player, onOther );
			var away = new Ray( eye.Position, eye.Rotation.Right );
			check.True( tool.Locked && tool.KeepPanel( player, away ) && tool.Aimed == other, "keep holds it while looking away" );
			tool.PanelKey( CircuitWireKeys.Keep, player, away );
			check.True( !tool.Locked && !tool.KeepPanel( player, away ), "keep again releases it" );

			tool.HoldPanel();
			check.True( tool.KeepPanel( player, ray ) && tool.Aimed == other, "pointing at the sheet holds the device" );

			tool.PanelKey( CircuitWireKeys.Close, player, onOther );
			tool.AimVisibleBody( player, onOther );
			check.True( tool.Aimed is null, "close keeps it shut while still aimed there" );
			tool.PanelKey( CircuitWireKeys.Keep, player, onOther );
			check.True( tool.Aimed == other, "keep reopens a closed panel" );

			tool.AimVisibleBody( player, new Ray( eye.Position, (ray.Project( 96 ) + eye.Rotation.Right * 200f - eye.Position).Normal ), true );
			check.True( tool.Aimed == other, "the menu cursor over nothing keeps the panel" );

			tool.AimVisibleBody( player, ray );
			check.True( tool.Aimed == first, "a clear aim at another device moves there at once" );
			tool.AimVisibleBody( player, new Ray( eye.Position, (ray.Project( 96 ) + eye.Rotation.Right * 5f - eye.Position).Normal ) );
			check.True( tool.Aimed == first, "a slip off the edge keeps the panel" );
			var wall = rig.Object( "wire_focus_wall", ray.Project( 28 ) );
			wall.AddComponent<BoxCollider>().Scale = new Vector3( 12, 12, 12 );
			tool.AimVisibleBody( player, ray );
			check.True( tool.Aimed is null, "a wall in front ends it" );
			wall.DestroyImmediate();
			other.GameObject.DestroyImmediate();
			tool.Aim( default );
			// A fresh tool: the sheet still holds the panel of the first for a moment.
			var fresh = rig.Object( "wire_focus_connect" ).AddComponent<CircuitWireTool>( false );
			fresh.AutoOpen = true;
			Connect( check, rig, fresh, player, first );
		}
		finally { End( rig ); }
		foreach ( var wiring in new[] { false, true } )
		{
			Door( check, false, wiring );
			Door( check, true, wiring );
			Lamp( check, wiring );
			Touching( check, wiring );
			Row( check, wiring );
		}
		Middle( check );
		return check.Result();
	}

	// The rig's objects would stay until the next frame, in the way of the next scene.
	static void End( CircuitTestRig rig )
	{
		foreach ( var go in Game.ActiveScene.GetAllObjects( true ).Where( x => x.Name.StartsWith( "circuit_test_" ) || x.Name.StartsWith( "wire_focus" ) ).ToList() )
			if ( go.IsValid() ) go.DestroyImmediate();
		rig.Dispose();
	}

	// The usual way: aiming only notes a part, a click opens it, and it stays until another click.
	static void Middle( CircuitCheck check )
	{
		var rig = new CircuitTestRig();
		try
		{
			var player = Player.FindLocalPlayer();
			var eye = player.EyeTransform;
			var size = new Vector3( 4, 4, 4 );
			var near = Device( rig, "gate.add", eye, new Vector3( 64, 0, 0 ), size );
			var middle = Device( rig, "gate.negate", eye, new Vector3( 80, 0, 0 ), size );
			var far = Device( rig, "gate.add", eye, new Vector3( 96, 0, 0 ), size );
			var side = Device( rig, "gate.negate", eye, new Vector3( 80, -64, 0 ), size );
			// In the player's hands, so the host takes its wires.
			var tool = rig.Keep( new GameObject( player.GameObject, true, "wire_focus_middle" ) ).AddComponent<CircuitWireTool>( false );
			check.True( !tool.AutoOpen, "middle mouse is the usual way" );
			var ray = To( eye, new Vector3( 64, 0, 0 ) );
			var onSide = To( eye, new Vector3( 80, -64, 0 ) );
			var away = To( eye, new Vector3( 10, 64, 0 ) );

			tool.AimOpened( player, ray );
			check.True( tool.Aimed is null && tool.Looked == near && tool.SheetPart == near && tool.OpensOnClick, "aiming notes the part and opens nothing" );
			foreach ( var part in new[] { near, middle, far, near } )
			{
				tool.OpenNext( player, ray );
				check.True( tool.Aimed == part, "middle mouse opens front to back and round again" );
				tool.AimOpened( player, ray );
				check.True( tool.Aimed == part && !tool.OpensOnClick, "and the opened part stays" );
			}
			tool.AimOpened( player, away );
			check.True( tool.Aimed == near && tool.Looked is null, "looking away keeps the panel" );
			tool.OpenNext( player, away );
			check.True( tool.Aimed == near, "middle mouse over nothing keeps it too" );
			tool.PanelKey( CircuitWireKeys.Keep, player, away );
			check.True( !tool.Locked, "the keep key has nothing to do" );

			tool.AimOpened( player, onSide );
			check.True( tool.Aimed == near && tool.Looked == side && tool.SheetPart == near && tool.OpensOnClick, "aiming at another part leaves the panel" );
			tool.OnPrimary();
			check.True( tool.Aimed == side && !tool.Connecting, "a left click opens that part and picks no port" );
			tool.PanelKey( CircuitWireKeys.Close, player, onSide );
			tool.AimOpened( player, onSide );
			check.True( tool.Aimed is null && tool.Looked == side, "close closes it" );
			tool.OpenNext( player, onSide );
			check.True( tool.Aimed == side, "and middle mouse opens it again" );

			// Output first, from the open part to one that opens by itself.
			tool.AimOpened( player, onSide );
			tool.OnPrimary();
			check.True( tool.Connecting && tool.PendingPart == side, "a click on the open part starts a wire" );
			tool.AimVisibleBody( player, ray, false, true );
			check.True( tool.Aimed == near, "the other end opens by aiming" );
			tool.SelectPort( near, near.Ports.FindInput( "A" ) );
			check.True( !tool.Connecting && near.WireInto( "A" ) is not null, "the wire is made" );
			tool.AimOpened( player, ray );
			check.True( tool.Aimed is null && tool.Looked == near, "and its panel closes" );

			// Cancelling on the part the player opened leaves it open.
			tool.OpenNext( player, onSide );
			tool.SelectPort( side, side.Ports.FindOutput( "Out" ) );
			tool.AimVisibleBody( player, onSide );
			tool.CancelWire();
			tool.AimOpened( player, onSide );
			check.True( tool.Aimed == side, "a cancelled wire leaves the opened part open" );

			tool.AutoOpen = true;
			tool.AimVisibleBody( player, ray, false, true );
			check.True( tool.Aimed == near, "the switch brings back opening by aiming" );
			tool.AutoOpen = false;
			tool.AimOpened( player, ray );
			check.True( tool.Aimed is null, "switching back closes what aiming opened" );

			tool.OpenNext( player, onSide );
			side.WorldPosition += eye.Rotation.Forward * 2000f;
			tool.AimOpened( player, away );
			check.True( tool.Aimed is null, "walking out of range closes it" );
			tool.Aim( default );
		}
		finally { End( rig ); }
	}

	// A device with a body of this size in units, turned to the player.
	static CircuitComponent Device( CircuitTestRig rig, string id, Transform eye, Vector3 offset, Vector3 size )
	{
		var part = rig.Spawn( id, eye.Position + eye.Rotation * offset );
		Body( part.GameObject, eye, size );
		return part;
	}

	static void Body( GameObject go, Transform eye, Vector3 size )
	{
		go.WorldRotation = eye.Rotation;
		go.WorldScale = size / 50f;
		go.AddComponent<ModelRenderer>().Model = Model.Cube;
		go.AddComponent<BoxCollider>().Scale = new Vector3( 50, 50, 50 );
	}

	static CircuitWireTool Tool( CircuitCheck check, CircuitTestRig rig, bool wiring )
	{
		var tool = rig.Object( "wire_focus_stack" ).AddComponent<CircuitWireTool>( false );
		tool.AutoOpen = true;
		if ( !wiring ) return tool;
		var source = rig.Spawn( "input.constant" );
		tool.SelectPort( source, source.Ports.FindOutput( "Out" ) );
		check.True( tool.Connecting, "a wire is in progress" );
		return tool;
	}

	static Ray To( Transform eye, Vector3 offset ) => new( eye.Position, (eye.Rotation * offset).Normal );

	static void Picks( CircuitCheck check, CircuitWireTool tool, Player player, Ray ray, CircuitComponent part, bool wiring, string what )
	{
		tool.AimVisibleBody( player, ray, false, true );
		check.True( tool.Aimed == part && tool.Connecting == wiring, what + (wiring ? ", with a wire" : "") );
	}

	static void Steps( CircuitCheck check, CircuitWireTool tool, Player player, Ray ray, CircuitComponent part, string what )
	{
		tool.PanelKey( CircuitWireKeys.Next, player, ray );
		check.True( tool.Aimed == part, what );
		tool.AimVisibleBody( player, ray );
		check.True( tool.Aimed == part, what + " and stays" );
	}

	// A button on a fading door. On the open door it is also the door's child.
	static void Door( CircuitCheck check, bool open, bool wiring )
	{
		var rig = new CircuitTestRig();
		try
		{
			var player = Player.FindLocalPlayer();
			var eye = player.EyeTransform;
			var go = rig.Keep( new GameObject( false, "wire_focus_door" ) );
			go.WorldPosition = eye.Position + eye.Rotation.Forward * 100f;
			Ownable.Set( go, Connection.Local );
			var prop = go.AddComponent<Prop>();
			prop.IsStatic = true;
			prop.Model = Model.Cube;
			go.WorldRotation = eye.Rotation;
			go.WorldScale = new Vector3( 4, 72, 84 ) / 50f;
			go.AddComponent<BoxCollider>().Scale = new Vector3( 50, 50, 50 );
			go.Enabled = true;
			var door = go.AddComponent<CircuitFadingDoor>();
			door.CatalogId = "control.fading_door";
			var button = Device( rig, "input.button", eye, new Vector3( 97, 0, 0 ), new Vector3( 3, 4, 4 ) );
			if ( open )
			{
				button.GameObject.SetParent( go, true );
				var source = (CircuitConstant)rig.Spawn( "input.constant" );
				source.Value = 0;
				Ownable.Set( source.GameObject, Connection.Local );
				CircuitSystem.Step( 0 );
				check.True( rig.Wire( source, "Out", door, "Open" ) is null, "the opener is wired" );
				CircuitSystem.Step( 0 );
				source.Value = 1;
				CircuitSystem.Step( 0 );
			}
			var state = open ? " on the open door" : " on the closed door";
			check.True( door.IsOpen == open, "the door is as wanted," + state );

			var tool = Tool( check, rig, wiring );
			var onButton = To( eye, new Vector3( 97, 0, 0 ) );
			var onDoor = To( eye, new Vector3( 97, 24, 0 ) );
			Picks( check, tool, player, onDoor, door, wiring, "the door is picked" + state );
			Picks( check, tool, player, onButton, button, wiring, "the button is picked" + state );
			Picks( check, tool, player, onDoor, door, wiring, "and the door again" + state );
			Picks( check, tool, player, onButton, button, wiring, "and the button again" + state );
			Steps( check, tool, player, onButton, door, "next goes from the button to the door behind" + state );
			tool.PanelKey( CircuitWireKeys.Next, player, onButton );
			check.True( tool.Aimed == button, "and back to the button" + state );
			if ( !wiring )
			{
				Picks( check, tool, player, onDoor, door, false, "the door is picked to keep" + state );
				tool.PanelKey( CircuitWireKeys.Keep, player, onDoor );
				check.True( tool.Locked && tool.KeepPanel( player, onButton ) && tool.Aimed == door, "a kept door panel stays" + state );
				check.True( !tool.KeepPanel( player, onButton, true ) && !tool.Locked, "a click on the button releases it" + state );
				Picks( check, tool, player, onButton, button, false, "and picks the button" + state );
			}
			tool.CancelWire();
			tool.Aim( default );
		}
		finally { End( rig ); }
	}

	// A lamp let into the front of a larger gate.
	static void Lamp( CircuitCheck check, bool wiring )
	{
		var rig = new CircuitTestRig();
		try
		{
			var player = Player.FindLocalPlayer();
			var eye = player.EyeTransform;
			var gate = Device( rig, "gate.add", eye, new Vector3( 96, 0, 0 ), new Vector3( 8, 12, 12 ) );
			var lamp = Device( rig, "display.lamp", eye, new Vector3( 92, 0, 0 ), new Vector3( 3, 3, 3 ) );
			var tool = Tool( check, rig, wiring );
			var onLamp = To( eye, new Vector3( 92, 0, 0 ) );
			var onGate = To( eye, new Vector3( 92, 4.5f, 0 ) );
			Picks( check, tool, player, onGate, gate, wiring, "the gate is picked beside its lamp" );
			Picks( check, tool, player, onLamp, lamp, wiring, "the lamp on a gate is picked" );
			Steps( check, tool, player, onLamp, gate, "next goes from the lamp to the gate" );
			tool.PanelKey( CircuitWireKeys.Next, player, onLamp );
			check.True( tool.Aimed == lamp, "and back to the lamp" );
			tool.CancelWire();
			tool.Aim( default );
		}
		finally { End( rig ); }
	}

	// Two gates side by side without a gap.
	static void Touching( CircuitCheck check, bool wiring )
	{
		var rig = new CircuitTestRig();
		try
		{
			var player = Player.FindLocalPlayer();
			var eye = player.EyeTransform;
			var left = Device( rig, "gate.add", eye, new Vector3( 96, 2, 0 ), new Vector3( 4, 4, 4 ) );
			var right = Device( rig, "gate.negate", eye, new Vector3( 96, -2, 0 ), new Vector3( 4, 4, 4 ) );
			var tool = Tool( check, rig, wiring );
			Picks( check, tool, player, To( eye, new Vector3( 94, 2, 0 ) ), left, wiring, "the left of two touching gates is picked" );
			Picks( check, tool, player, To( eye, new Vector3( 94, -2, 0 ) ), right, wiring, "and the right one" );
			Picks( check, tool, player, To( eye, new Vector3( 94, 0.2f, 0 ) ), left, wiring, "and the left one at its edge" );
			for ( var i = 0; i < 6; i++ )
			{
				tool.AimVisibleBody( player, To( eye, new Vector3( 94, i % 2 == 0 ? -0.2f : 0.2f, 0 ) ) );
				check.True( tool.Aimed == left, "shaking over the seam does not flicker" );
			}
			tool.CancelWire();
			tool.Aim( default );
		}
		finally { End( rig ); }
	}

	// Three in a row, one behind the other.
	static void Row( CircuitCheck check, bool wiring )
	{
		var rig = new CircuitTestRig();
		try
		{
			var player = Player.FindLocalPlayer();
			var eye = player.EyeTransform;
			var near = Device( rig, "gate.add", eye, new Vector3( 64, 0, 0 ), new Vector3( 4, 4, 4 ) );
			var middle = Device( rig, "gate.negate", eye, new Vector3( 80, 0, 0 ), new Vector3( 4, 4, 4 ) );
			var far = Device( rig, "gate.add", eye, new Vector3( 96, 0, 0 ), new Vector3( 4, 4, 4 ) );
			var tool = Tool( check, rig, wiring );
			var ray = To( eye, new Vector3( 64, 0, 0 ) );
			Picks( check, tool, player, ray, near, wiring, "the nearest of three is picked" );
			Steps( check, tool, player, ray, middle, "next goes to the second of three" );
			Steps( check, tool, player, ray, far, "next goes to the third of three" );
			Steps( check, tool, player, ray, near, "next wraps to the nearest of three" );
			tool.CancelWire();
			tool.Aim( default );
		}
		finally { End( rig ); }
	}

	// Connecting never leaves the panel stuck: the next device aimed at gets it at once.
	static void Connect( CircuitCheck check, CircuitTestRig rig, CircuitWireTool tool, Player player, CircuitComponent first )
	{
		var eye = player.EyeTransform;
		var second = rig.Spawn( "gate.negate", eye.Position + (eye.Rotation.Forward + eye.Rotation.Right * 0.8f) * 96f );
		second.GameObject.AddComponent<BoxCollider>().Scale = new Vector3( 3, 3, 3 );
		var toFirst = new Ray( eye.Position, (first.WorldPosition - eye.Position).Normal );
		var toSecond = new Ray( eye.Position, (second.WorldPosition - eye.Position).Normal );

		// Several wires in a row, output first.
		for ( var i = 1; i <= 2; i++ )
		{
			tool.AimVisibleBody( player, toFirst );
			check.True( tool.Aimed == first && tool.AimedPort?.Id == "Out", "the first device is aimed for wire " + i );
			tool.OnPrimary();
			check.True( tool.Connecting && !tool.Locked, "a clicked port starts wire " + i + " and locks nothing" );
			tool.AimVisibleBody( player, toSecond );
			check.True( tool.Aimed == second && tool.AimedPort?.Id == "A", "the panel goes to the second device" );
			tool.OnPrimary();
			check.True( !tool.Connecting && !tool.Locked && !tool.KeepPanel( player, toFirst ), "a finished wire keeps no panel" );
		}
		tool.AimVisibleBody( player, toFirst );
		check.True( tool.Aimed == first, "the next aimed device gets the panel" );

		// Input first.
		tool.AimVisibleBody( player, toSecond );
		tool.SelectPort( second, second.Ports.FindInput( "A" ) );
		tool.AimVisibleBody( player, toFirst );
		tool.OnPrimary();
		check.True( !tool.Connecting && !tool.Locked, "input first ends the same way" );
		tool.AimVisibleBody( player, toSecond );
		check.True( tool.Aimed == second, "and frees the panel too" );

		// A refused end keeps the wire, not the panel.
		tool.SelectPort( second, second.Ports.FindOutput( "Out" ) );
		check.True( !tool.SelectPort( first, first.Ports.FindOutput( "Out" ) ) && tool.Connecting && !tool.Locked, "a refused end keeps the wire open" );
		tool.AimVisibleBody( player, toFirst );
		check.True( tool.Aimed == first, "and the panel still follows the aim" );
		tool.CancelWire();

		// A panel kept on purpose lets go when a wire leaves it, and does not lock onto the other end.
		tool.AimVisibleBody( player, toFirst );
		tool.PanelKey( CircuitWireKeys.Keep, player, toFirst );
		tool.OnPrimary();
		check.True( tool.Locked && tool.Connecting, "a kept panel stays kept while its own port is clicked" );
		tool.AimVisibleBody( player, toSecond );
		check.True( tool.Aimed == second && !tool.Locked, "the wire takes the lock off at the other device" );
		tool.OnPrimary();
		tool.AimVisibleBody( player, toFirst );
		check.True( !tool.Connecting && tool.Aimed == first, "and nothing sticks afterwards" );
		tool.Aim( default );
	}
}
