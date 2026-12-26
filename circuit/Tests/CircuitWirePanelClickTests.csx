using Sandbox.UI;

/// <summary>Run in Play over multiple frames so the real panel receives queued mouse events.</summary>
public sealed class CircuitWirePanelClickTests
{
	static readonly CircuitWirePanelClickTests test = new();
	CircuitTestRig rig;
	CircuitWireTool tool;
	CircuitComponent source, target, other;
	CircuitWire cable;
	CircuitWireToolSheet sheet;
	Panel body;
	int step;
	readonly CircuitPortMarkers overlay = new();
	readonly CircuitPortCardLayout layout = new();
	readonly List<CircuitPortMarker> markers = new();

	// Reuse the exact same marker objects across hide/show and a complete tool switch.
	string CheckCards( int phase )
	{
		if ( phase > 7 ) return null;
		var scene = Game.ActiveScene;
		var surfaces = scene.GetAllObjects( true ).Where( x => x.Name == "circuit_port_cards" && x.Enabled ).ToList();
		if ( phase % 2 == 1 )
		{
			if ( surfaces.Count != 0 ) return "port cards remained after hiding";
			if ( phase == 7 ) return null;
			if ( markers.Count == 0 ) CircuitPortPick.Build( target.Ports, markers );
			var camera = scene.Camera;
			layout.Place( markers, camera.WorldPosition + camera.WorldRotation.Forward * 96f, 4f,
				camera.WorldPosition, camera.WorldRotation.Up );
			overlay.Draw( markers, true, markers[0].Port, layout );
		}
		else
		{
			if ( surfaces.Count != 1 ) return $"expected one port card group at {phase}";
			var display = surfaces[0].GetComponent<Sandbox.WorldPanel>();
			if ( !display.IsValid() || !display.RenderOptions.Overlay || display.RenderOptions.Game || display.InteractionRange != 0f )
				return $"wire cards lost their non-interactive overlay at {phase}";
			var panel = display.GetPanel();
			var labels = panel.Descendants.OfType<Label>().Where( x => x.HasClass( "wire-port-id" ) &&
				x.IsVisible && x.Box.Rect.Height > 0 && x.Box.Rect.Width > 0 ).ToList();
			if ( labels.Count != markers.Count || markers.Any( m => !labels.Any( x => x.Text == m.Port.Id ) ) )
				return $"missing port label after draw at {phase}";
			if ( phase == 2 ) overlay.Hide();
			else overlay.Close();
		}
		return null;
	}

	public static string Run() => test.Advance();

	public static string Cleanup()
	{
		if ( test.rig is not null )
		{
			test.overlay.Close();
			test.markers.Clear();
			test.body?.Delete( true );
			test.rig.Dispose();
			test.rig = null;
			test.body = null;
			test.sheet = null;
			test.source = test.target = test.other = null;
			test.tool = null;
			test.cable = null;
		}
		test.step = 0;
		return "";
	}

	string Click( Panel panel )
	{
		if ( panel is null ) return $"missing control at step {step}";
		panel.CreateEvent( new MousePanelEvent( "onclick", panel, "mouseleft" ) );
		return "WAIT";
	}

	string Advance()
	{
		var phase = step++;
		if ( phase == 0 )
		{
			rig = new CircuitTestRig();
			var holder = rig.Object( "circuit_wire_click_fixture" );
			holder.NetworkMode = NetworkMode.Never;
			holder.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			var screen = holder.AddComponent<ScreenPanel>();
			body = screen.GetPanel().AddChild<Panel>();
			body.Style.Width = Length.Pixels( 325 );
			body.Style.Height = Length.Percent( 100 );
			body.Style.FlexDirection = FlexDirection.Column;
			body.Style.OverflowY = OverflowMode.Scroll;
			tool = holder.AddComponent<CircuitWireTool>();
			tool.Matching = false;
			tool.FollowAim = true;
			source = rig.Spawn( "input.constant", Vector3.Left * 40 );
			target = rig.Spawn( "gate.add", Vector3.Forward * 64 );
			other = rig.Spawn( "gate.add", Vector3.Forward * 128 );
			if ( rig.Wire( source, "Out", target, "A" ) is not null ) return "fixture wire failed";
			cable = target.WireInto( "A" );
			Aim( tool, target );
			sheet = Open( tool, body );
			return sheet is null ? "missing sheet" : "WAIT";
		}
		if ( target.WireInto( "A" ) != cable || target.WireInto( "B" ) is not null )
			return $"draft mutated real graph at step {phase}";
		var cards = CheckCards( phase );
		if ( cards is not null ) return cards;
		var b = Port( sheet, "B", true );
		var pendingB = tool.PendingPart == target && tool.PendingPort == target.Ports.FindInput( "B" );
		switch ( phase )
		{
			case 1: return Click( b );
			case 2:
				if ( !pendingB || !Feedback( b, "pending" ) ) return "input B was not selected or marked";
				return Click( Find( sheet, "wire-cancel" ) );
			case 3:
				if ( tool.Connecting ) return "cancel left pending wire";
				Aim( tool, other );
				return Click( b );
			case 4:
				if ( tool.Connecting ) return "stale input accepted";
				return Click( b );
			case 5:
				if ( tool.PendingPart != other || tool.PendingPort != other.Ports.FindInput( "B" ) ) return "new B not selected";
				return Click( b );
			case 6:
				if ( tool.Connecting ) return "same input did not cancel";
				Aim( tool, source );
				return "WAIT";
			case 7: return Click( Port( sheet, "Out", false ) );
			case 8:
				if ( tool.PendingPart != source || tool.PendingPort != source.Ports.FindOutput( "Out" ) ||
					!Feedback( Port( sheet, "Out", false ), "pending" ) ) return "output not selected or marked";
				Aim( tool, target );
				return "WAIT";
			case 9:
				if ( !Feedback( b, "wire-compatible" ) ) return "no compatible marker";
				return Click( Find( sheet, "wire-cancel" ) );
			case 10:
				if ( tool.Connecting ) return "output cancel failed";
				if ( !CircuitCableView.SetVisibility( target, "A", CircuitCableView.Snapshot( target ), true ) ) return "revision fixture failed";
				return Click( Find( Port( sheet, "A", true ), "wire-edit" ) );
			case 11:
				if ( tool.Connecting || tool.Editing ) return "stale nested edit accepted";
				return Click( Find( Port( sheet, "A", true ), "wire-edit" ) );
			case 12:
				if ( !tool.Editing || tool.EditFrom != source || tool.EditOutput != "Out" || tool.EditTo != target ||
					tool.EditInput != "A" || tool.PickingEndpoint || !Feedback( Port( sheet, "A", true ), "wire-current" ) )
					return "nested edit changed selection or lacked current marker";
				return Click( b );
			case 13:
				if ( tool.EditInput != "A" ) return "unarmed edit changed endpoint";
				return Click( Find( sheet, "wire-edit-target" ) );
			case 14:
				if ( !tool.PickingEndpoint ) return "target action did not arm";
				return Click( b );
			case 15:
				if ( !tool.Editing || tool.EditInput != "B" || tool.EditTo != target || tool.PickingEndpoint ) return "draft target did not change";
				return Click( Find( sheet, "wire-cancel" ) );
			case 16:
				if ( tool.Editing || tool.Connecting ) return "edit cancel failed";
				tool.Enabled = false;
				return Click( b );
			case 17:
			case 20:
				if ( tool.Connecting ) return "inactive click or reopened cancel failed";
				sheet.Delete( true );
				tool.Enabled = true;
				Aim( tool, target );
				sheet = Open( tool, body );
				return "WAIT";
			case 18:
			case 21:
				if ( body.Descendants.OfType<CircuitWireToolSheet>().Count() != 1 ) return "expected one reopened sheet";
				return Click( b );
			case 19:
			case 22:
				if ( !pendingB || !Feedback( b, "pending" ) ) return $"reopened click failed at step {phase}";
				return Click( Find( sheet, "wire-cancel" ) );
			case 23:
				if ( tool.Connecting ) return "final Cancel failed";
				return Click( Find( sheet, "wire-pin" ) );
			case 24:
				if ( tool.Pinned != target ) return "pin failed after reopen";
				return Click( Find( sheet, "wire-follow" ) );
			case 25:
				if ( tool.FollowAim ) return "follow did not turn off";
				Aim( tool, source );
				return "WAIT";
			case 26:
				if ( tool.Aimed != source || tool.SheetPart != target || b is null ) return "pin did not retain input rows";
				return Click( Find( sheet, "wire-pin" ) );
			case 27:
				if ( tool.Pinned.IsValid() || b is not null ) return "unpin left stale input rows";
				return Click( Find( sheet, "wire-follow" ) );
			case 28:
				if ( !tool.FollowAim || tool.SheetPart != source || Port( sheet, "Out", false ) is null )
					return "live output did not return";
				if ( tool.Combine != CircuitCombine.Single || Find( sheet, "wire-combine" ) is not null )
					return "Wire should start in Single with Combine inputs out of the list";
				// A mode other than Single is always listed, so it can't apply unseen.
				tool.Combine = CircuitCombine.Sum;
				return "WAIT";
			case 29:
				var choices = sheet.Descendants.OfType<Panel>().Where( x => x.HasClass( "wire-combine" ) ).ToList();
				// Listed by kind: Single and First, then On/off, Number, Object, Text and List's own.
				if ( choices.Count != CircuitCombine.Last + 1 || choices.Count( x => x.HasClass( "wire-selected" ) ) != 1 ||
					!choices[4].HasClass( "wire-selected" ) )
					return "missing input choices";
				return Click( choices[0] );
			case 30:
				if ( tool.Combine != CircuitCombine.Single || tool.Connecting || Find( sheet, "wire-combine" ) is not null )
					return "Single did not select and close Combine inputs";
				return "";
		}
		return "invalid phase";
	}

	static CircuitWireToolSheet Open( CircuitWireTool tool, Panel body )
	{
		tool.BuildSettingsSheet( body );
		return body.Descendants.OfType<CircuitWireToolSheet>().FirstOrDefault();
	}

	static void Aim( CircuitWireTool tool, CircuitComponent part ) =>
		tool.Aim( new ToolMode.SelectionPoint { GameObject = part.GameObject, LocalTransform = new Transform() } );

	static Panel Port( Panel sheet, string name, bool input ) =>
		sheet.Descendants.OfType<Panel>().FirstOrDefault( x => x.HasClass( "circuit-port-row" ) &&
			x.HasClass( "output" ) != input && x.Descendants.OfType<Label>().Any( label =>
				label.HasClass( "circuit-port-name" ) && label.Text == name ) );

	static Panel Find( Panel root, string cls ) =>
		root?.Descendants.OfType<Panel>().FirstOrDefault( x => x.HasClass( cls ) );

	static bool Feedback( Panel row, string cls ) =>
		row is not null && row.HasClass( cls ) && Find( row, "wire-compat" ) is IconPanel;
}
