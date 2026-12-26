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
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
