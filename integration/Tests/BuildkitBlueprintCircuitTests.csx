/// <summary>
/// Blueprint copies and pastes a wired Circuit contraption that also uses Sandbox's own wires: a stock
/// ButtonEntity feeds a Circuit AND gate (a stamped ManualLink pair and a SignalConnection), a Circuit
/// constant feeds the gate's other input, and the gate drives a Circuit lamp (a Circuit wire) and a stock
/// PointLightEntity (a native signal). After the paste every wire of the copy points at the pasted
/// objects, never the originals, signals flow through the copy on their own, and the originals keep
/// working without touching the copy.
/// </summary>
public static class BuildkitBlueprintCircuitTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -2 );
		try
		{
			var button = rig.Prop( new Vector3( 0f, 0f, 0f ), "bk_button" ).AddComponent<ButtonEntity>();
			var and = rig.Circuit( "gate.and", new Vector3( 60f, 0f, 0f ), "bk_and" );
			var constant = (CircuitConstant)rig.Circuit( "input.constant", new Vector3( 60f, 60f, 0f ), "bk_const" );
			constant.Value = 1;
			var lamp = (CircuitLamp)rig.Circuit( "display.lamp", new Vector3( 120f, 0f, 0f ), "bk_lamp" );
			var light = rig.Prop( new Vector3( 120f, 60f, 0f ), "bk_light" ).AddComponent<PointLightEntity>();
			light.On = false;
			var andGate = (CircuitAndGate)and;
			var originalId = and.WireUUID;
			and.WireLabel = "North gate";
			lamp.WireLabel = originalId;
			check.True( originalId == and.GameObject.Id.ToString( "D" ) && and.GameObject.Id != Guid.Empty, "automatic wire UUID" );

			check.Equal( null, rig.Wire( constant, "Out", and, "B" ), "the constant wires into AND.B" );
			check.Equal( null, rig.Wire( and, "Out", lamp, "On" ), "AND wires into the lamp" );
			BuildkitRig.StockWire( button, button.Pressed, "Pressed", and, "A" );
			BuildkitRig.StockWire( and, andGate.Out, "Out", light, "On" );

			// The original works: the button lights the lamp and the stock light through AND.
			CircuitSystem.Step( 0 );
			check.True( and.Input( "B" ).IsOn, "the constant reaches AND.B" );
			button.Pressed.Emit( button, true );
			check.True( BuildkitRig.Bool( and ), "pressing the button turns AND on" );
			check.True( lamp.ShowingLit, "the Circuit lamp lights" );
			check.True( light.On, "the stock light turns on" );
			button.Pressed.Emit( button, false );
			check.True( !lamp.ShowingLit && !light.On, "releasing turns both off" );

			// Copy from the button: the stock wire's link pair takes in the gate, and Circuit's pairs the rest.
			var text = rig.Copy( button.GameObject );
			check.True( text is not null, "the contraption copies: " + rig.LastReason );
			check.Equal( 5, rig.LastCount, "the copy takes all five props" );
			if ( text is null ) return check.Result();

			var roots = rig.Paste( new Vector3( 0f, 0f, 400f ) );
			check.True( roots.Count == 5, "the paste brings in five roots: " + rig.LastReason );
			var originals = new[] { button.GameObject, and.GameObject, constant.GameObject, lamp.GameObject, light.GameObject };
			check.True( roots.All( x => !originals.Contains( x ) ), "the pasted roots are new objects" );

			var copyButton = BuildkitRig.Named( roots, "bk_button" )?.Components.Get<ButtonEntity>( FindMode.EverythingInSelf );
			var copyAnd = BuildkitRig.CircuitOn( roots, "bk_and" ) as CircuitAndGate;
			var copyConstant = BuildkitRig.CircuitOn( roots, "bk_const" ) as CircuitConstant;
			var copyLamp = BuildkitRig.CircuitOn( roots, "bk_lamp" ) as CircuitLamp;
			var copyLight = BuildkitRig.Named( roots, "bk_light" )?.Components.Get<PointLightEntity>( FindMode.EverythingInSelf );
			check.True( copyButton is not null && copyAnd is not null && copyConstant is not null && copyLamp is not null && copyLight is not null, "every part is pasted" );
			if ( copyButton is null || copyAnd is null || copyConstant is null || copyLamp is null || copyLight is null ) return check.Result();

			check.Equal( "North gate", copyAnd.WireLabel, "device label survives paste" );
			check.Equal( originalId, copyLamp.WireLabel, "a UUID-shaped label stays literal" );
			check.True( copyAnd.WireUUID != originalId && copyAnd.WireUUID != copyLamp.WireUUID &&
				and.WireUUID == originalId, "fresh UUIDs on copies, original unchanged" );

			// Ownership: every pasted root carries its own Ownable and belongs to the paster, and Circuit
			// reads that owner for the pasted components (what its per-player cap counts).
			foreach ( var root in roots )
			{
				var ownable = root.Components.Get<Ownable>( FindMode.EverythingInSelf );
				check.True( ownable.IsValid() && ownable.Owner == rig.Caller, "the pasted root " + root.Name + " belongs to the paster" );
			}
			check.True( copyAnd.Owner == rig.Caller && copyConstant.Owner == rig.Caller && copyLamp.Owner == rig.Caller, "the pasted Circuit components report the paster as owner" );

			// Circuit wires: remapped to the copies, data on the pasted components, with the group
			// pair copied along and remapped to the pasted roots.
			var lampWire = copyLamp.WireInto( "On" );
			check.True( lampWire is not null && lampWire.Source == copyAnd, "the lamp's wire reads the pasted AND, not the original" );
			check.True( lampWire?.Format == 1 && lampWire.Link is null, "the pasted wire is data (no per-wire object)" );
			var lampPair = PairBetween( copyLamp.GameObject, copyAnd.GameObject );
			check.True( lampPair.IsValid(), "a group pair came with the paste" );
			check.True( lampPair?.Root == copyLamp.GameObject, "it sits under the pasted lamp's root" );
			var lampPartner = lampPair?.Components.Get<ManualLink>( FindMode.EverythingInSelf )?.Body;
			check.True( lampPartner.IsValid() && lampPartner.Root == copyAnd.GameObject, "and points at the pasted AND" );
			var constWire = copyAnd.WireInto( "B" );
			check.True( constWire is not null && constWire.Source == copyConstant, "AND.B reads the pasted constant" );
			check.Equal( 1.0, (double)copyConstant.Value, "the constant keeps its setting" );

			// Stock wires: the SignalConnections and the stamped link pairs point at the copies.
			var pressConnection = copyButton.Pressed.Connections.FirstOrDefault();
			check.True( pressConnection is not null && pressConnection.Target == copyAnd, "the button's stock wire feeds the pasted AND" );
			var outConnection = copyAnd.Out.Connections.FirstOrDefault();
			check.True( outConnection is not null && outConnection.Target == copyLight, "AND's stock wire drives the pasted light" );
			var stamped = copyButton.GameObject.Components.GetAll<ManualLink>( FindMode.EverythingInDescendants ).FirstOrDefault( x => x.SignalSource is not null );
			check.True( stamped is not null && stamped.SignalSource == copyButton && stamped.SignalTarget == copyAnd, "the stamped link pair carries the pasted wire" );
			check.True( stamped?.Body.IsValid() == true && stamped.Body.Root == copyAnd.GameObject, "and its other end is on the pasted AND" );

			// Signals flow through the copy alone.
			CircuitSystem.Step( 0 );
			check.True( copyAnd.Input( "B" ).IsOn, "the pasted constant reaches the pasted AND" );
			copyButton.Pressed.Emit( copyButton, true );
			check.True( BuildkitRig.Bool( copyAnd ), "pressing the pasted button turns the pasted AND on" );
			check.True( copyLamp.ShowingLit, "the pasted lamp lights" );
			check.True( copyLight.On, "the pasted stock light turns on" );
			check.True( !BuildkitRig.Bool( and ) && !lamp.ShowingLit && !light.On, "the originals stay off" );

			// The originals keep working, without touching the copy.
			CircuitSystem.Step( 0 );
			copyButton.Pressed.Emit( copyButton, false );
			button.Pressed.Emit( button, true );
			check.True( lamp.ShowingLit && light.On, "the original lights again from its own button" );
			check.True( !copyLamp.ShowingLit && !copyLight.On, "the copy went off on its own release" );
			check.True( and.Wires.All( x => x.Source == constant ) && lamp.WireInto( "On" )?.Source == and, "the original wires still read the originals" );
			check.True( button.Pressed.Connections.All( x => x.Target == and ), "the original stock wire still feeds the original AND" );
		}
		finally
		{
			rig.Clean();
		}

		return check.Result();
	}

	// The tagged group pair under one root whose partner is under the other.
	static GameObject PairBetween( GameObject target, GameObject source )
	{
		foreach ( var child in target.Children )
		{
			if ( !child.IsValid() || !child.Tags.Has( CircuitGrouping.Tag ) ) continue;
			var body = child.Components.Get<ManualLink>( FindMode.EverythingInSelf )?.Body;
			if ( body.IsValid() && body.Root == source ) return child;
		}

		return null;
	}
}
