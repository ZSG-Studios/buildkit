/// <summary>Wire sheet and world selection share a draft. Only Save changes a live endpoint.</summary>
public static class CircuitWireEditToolTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "local player for the real Wire action chain" );
		if ( !player.IsValid() ) return check.Result();
		var rig = new CircuitTestRig();
		try
		{
			var holder = rig.Keep( new GameObject( player.GameObject, true, "circuit_test_wire_edit" ) );
			var tool = holder.AddComponent<CircuitWireTool>( false );
			var source = rig.Spawn( "gate.add", new Vector3( 0, 0, 600 ) );
			var alternate = rig.Spawn( "gate.negate", new Vector3( 0, 40, 600 ) );
			var target = rig.Spawn( "gate.add", new Vector3( 40, 0, 600 ) );
			var other = rig.Spawn( "gate.add", new Vector3( 40, 40, 600 ) );
			var info = rig.Spawn( "sensor.object_info", new Vector3( 80, 40, 600 ) );
			tool.Aim( new ToolMode.SelectionPoint { GameObject = source.GameObject, LocalTransform = new Transform() } );
			check.True( tool.FollowAim && tool.SheetPart == source, "Wire follows aim by default" );
			tool.TogglePin();
			tool.Aim( default );
			check.True( tool.Pinned == source && tool.Shown == source, "pin keeps values when aiming away" );
			tool.Aim( new ToolMode.SelectionPoint { GameObject = target.GameObject, LocalTransform = new Transform() } );
			check.True( tool.SheetPart == target, "follow can temporarily inspect another part" );
			tool.FollowAim = false;
			check.True( tool.SheetPart == source && tool.Aimed == target, "pin stays independent of the world pick" );
			tool.Unpin();
			check.True( tool.SheetPart is null, "unpin releases fixed rows" );
			tool.FollowAim = true;

			var output = source.Ports.FindOutput( "Out" );
			var input = target.Ports.FindInput( "A" );
			check.True( !tool.SelectPort( target, output ) && !tool.Connecting, "reject another part's stale row" );
			check.True( tool.SelectPort( target, input ) && tool.Connecting, "sheet begins input first" );
			check.True( tool.SelectPort( target, input ) && !tool.Connecting, "same row cancels" );
			check.True( tool.SelectPort( target, input ) && tool.SelectPort( source, output ) && !tool.Connecting,
				"sheet reselects and finishes a connection" );
			var original = target.WireInto( "A" );
			check.True( original is not null && original.Source == source, "the panel action created the real wire" );
			if ( original is null ) return check.Result();
			check.True( rig.Wire( source, "Out", other, "A" ) is null, "occupied fan-out sibling" );
			var sibling = other.WireInto( "A" );
			var snapshot = CircuitCableView.Snapshot( target );
			tool.WirePaint = 8;
			check.True( tool.EditRoute( target, "A", snapshot ) && tool.EditFrom == source && tool.EditTo == target &&
				tool.EditInput == "A" && tool.EditOutput == "Out", "open only the selected fan-out branch" );
			var next = alternate.Ports.FindOutput( "Out" );
			check.True( !tool.SelectPort( alternate, next ) && tool.EditFrom == source, "no implicit endpoint pick or save" );
			check.True( tool.PickEndpoint( false ) &&
				!tool.SelectPort( info, info.Ports.FindInput( "Object" ) ) && tool.PickingEndpoint, "wrong type leaves the picker armed" );
			check.True( tool.PickEndpoint( true ) && tool.PickingSource && tool.SelectPort( alternate, next ) && tool.EditFrom == alternate && !tool.PickingEndpoint, "change source" );
			check.True( tool.PickEndpoint( false ) && !tool.SetEndpoint( other, other.Ports.FindInput( "A" ) ) &&
				tool.PickingEndpoint && tool.EditTo == target, "occupied input refused" );
			check.True( tool.SelectPort( other, other.Ports.FindInput( "B" ) ) && tool.EditTo == other && tool.EditInput == "B",
				"change destination without touching its sibling" );
			tool.DraftPaint = 3;
			tool.VisibleCable = true;
			tool.CableWidth = 0.6f;
			check.True( tool.PlaceBend( null, new Vector3( 20, 50, 600 ) ) && tool.PreviewPaint == 3 && tool.WirePaint == 8,
				"draft settings stay separate" );
			check.True( target.WireInto( "A" ) == original && other.WireInto( "A" ) == sibling && other.WireInto( "B" ) is null,
				"the host retains both branches until save" );
			tool.PickEndpoint( true );
			tool.CancelWire();
			check.True( !tool.Editing && !tool.Connecting && !tool.PickingEndpoint && tool.EditFrom is null && tool.EditTo is null &&
				tool.Bends == 0 && !tool.VisibleCable && tool.CableWidth == 0.2f && tool.DraftPaint == 8,
				"reload cancels an armed edit and restores next-wire defaults" );
			check.True( target.WireInto( "A" ) == original && original.Route is null && other.WireInto( "A" ) == sibling &&
				other.WireInto( "B" ) is null && tool.EditRoute( target, "A", snapshot ), "original remains editable after cancel" );
			tool.CancelWire();
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}
}
