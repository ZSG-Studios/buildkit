// Synchronous display fixture. Supply the replicated fields directly, without creating host deliveries or undo records.
var scene = Game.ActiveScene;
if ( !scene.IsValid() || !Networking.IsHost || Connection.Local == null || Connection.All.Count() != 1 ||
	scene.Name != "testing_scene" || CircuitSystem.State().Stepping ) return "FAIL WireDisplayEdge requires idle solo Play";
var registry = CircuitWireRegistry.State();
var revision = registry.Revision;
var ids = registry.Ids.ToArray();
var segments = registry.CableSegments;
var hooks = CircuitHost.Hooks();
var attach = hooks.Attach;
var detach = hooks.Detach;
GameObject upstream = null, downstream = null, holder = null, pool = null;
Sandbox.UI.Panel root = null;
var result = "FAIL WireDisplayEdge incomplete";
try
{
	upstream = new GameObject( false, "bk_wire_display_source" );
	downstream = new GameObject( false, "bk_wire_display_target" );
	holder = new GameObject( false, "bk_wire_display_tool" );
	var source = upstream.AddComponent<CircuitVectorSplitGate>();
	var target = downstream.AddComponent<CircuitAddGate>();
	source.CatalogId = "gate.vector_split";
	target.CatalogId = "gate.add";
	source.WireLabel = "North split";
	target.WireLabel = "North sum";
	// Keep the built-in registry and panel lifecycle. Exclude only these two objects from the host simulation.
	hooks.Attach = ( CircuitComponent part ) => { if ( part != source && part != target ) attach?.Invoke( part ); };
	hooks.Detach = ( CircuitComponent part ) => { if ( part != source && part != target ) detach?.Invoke( part ); };
	if ( !scene.GetAll<CircuitLookPanels>().Any() ) pool = CircuitLookPanels.Ensure( scene ).GameObject;
	upstream.Enabled = true;
	downstream.Enabled = true;
	var sourceId = upstream.Id.ToString( "D" );
	var targetId = downstream.Id.ToString( "D" );
	var x = new CircuitWire { Source = source, Output = "X", Input = "A", Format = 1, Combine = CircuitCombine.Sum };
	var y = new CircuitWire { Source = source, Output = "Y", Input = "A", Format = 1, Combine = CircuitCombine.Sum };
	target.Wires.Add( x );
	target.Wires.Add( y );
	source.WireEnds = $"out:X={targetId}/A out:Y={targetId}/A";
	target.WireEnds = $"in:A={sourceId}/X in:A={sourceId}/Y";
	target.WiredInputs = ",A,";
	target.WireModes = "A=3";
	target.WireSources = sourceId;
	var ink = new CircuitWireInk();
	var bend = new CircuitRoute { Width = 0.4f };
	bend.Points.Add( new CircuitBend { Fixed = true, Offset = new Vector3( 16, 32, 48 ) } );
	var start = CircuitCableView.Snapshot( target );
	if ( CircuitCableView.SetRoute( target, "A", start, bend ) ||
		CircuitCableView.SetVisibility( target, "A", start, true ) ||
		CircuitCableView.SetRoute( target, "A", start, bend, source, "Z" ) ||
		CircuitCableView.Snapshot( target ) != start || x.Route != null || y.Route != null )
		return "FAIL ambiguous or absent endpoint accepted";
	if ( !CircuitCableView.SetRoute( target, "A", start, bend, source, "Y" ) ||
		CircuitCableView.SetVisibility( target, "A", start, true, source, "X" ) ||
		x.Route != null || y.Route == null || y.Route == bend || y.Route.Points.Count != 1 ||
		y.Route.Points[0] == bend.Points[0] || y.Route.Points[0].Offset != bend.Points[0].Offset )
		return "FAIL exact Y bend or stale X snapshot";
	var view = downstream.GetComponent<CircuitCableView>( true );
	if ( !view.IsValid() || view.Paths.Count != 1 || view.Paths[0] != y ) return "FAIL Y route inventory";
	var original = y.Route;
	var counts = new List<int>();
	foreach ( var step in new int[] { 0, 1, 2, 3, 4 } )
	{
		// Hidden bend, visible bend, both visible, X straight again, Y hidden again.
		var output = step == 1 || step == 4 ? "Y" : "X";
		if ( step != 0 && !CircuitCableView.SetVisibility( target, "A", CircuitCableView.Snapshot( target ), step <= 2, source, output ) )
			return $"FAIL visibility step={step}";
		ink.ReadTarget( target, view );
		var both = step == 2;
		var straight = CircuitWireDrawer.DrawIndex( ink, view, 0 );
		if ( ink.Sources.Count != 1 || ink.Sources[0].Incoming != 2 || straight == both ||
			CircuitWireDrawer.Straight( ink, view, upstream.Id, 0 ) != straight ||
			view.Paths.Count != (both ? 2 : 1) || !view.Paths.Contains( y ) || view.Paths.Contains( x ) != both ||
			y.Route != original || y.Route.Visible != (step > 0 && step < 4) || y.Route.Points.Count != 1 ||
			(x.Route?.Visible == true) != both ) return $"FAIL sibling display step={step}";
		counts.Add( straight ? 1 : 0 );
	}

	var tool = holder.AddComponent<CircuitWireTool>( false );
	tool.FollowAim = true;
	tool.Combine = CircuitCombine.Sum; // a mode other than Single keeps the six choices on the sheet
	root = new Sandbox.UI.Panel();
	tool.Aim( new ToolMode.SelectionPoint { GameObject = downstream, LocalTransform = new Transform() } );
	var sheet = new CircuitWireToolSheet( tool );
	root.AddChild( sheet );
	var rowsChecked = 0;
	var labelsChecked = 0;
	var beforeSource = source.WireRevision;
	var beforeTarget = target.WireRevision;
	foreach ( var incoming in new bool[] { true, false } )
	{
		var watched = incoming ? downstream : upstream;
		CircuitComponent peer = incoming ? (CircuitComponent)source : target;
		tool.Aim( new ToolMode.SelectionPoint { GameObject = watched, LocalTransform = new Transform() } );
		foreach ( var pass in new int[] { 0, 1, 2 } )
		{
			if ( pass == 1 ) peer.WireLabel = incoming ? "South split" : "South sum";
			if ( pass == 2 ) peer.WireLabel = "";
			sheet.Tick();
			var rows = sheet.Descendants.Where( p => p.HasClass( "wire-endpoint" ) ).ToArray();
			if ( rows.Length != 2 || sheet.Descendants.Count( p => p.HasClass( "wire-combine" ) ) != 6 ||
				sheet.Descendants.OfType<Sandbox.UI.Label>().Count( l => l.HasClass( "wire-uuid" ) && l.Selectable && l.Text == watched.Id.ToString( "D" ) ) != 1 )
				return $"FAIL sheet inventory incoming={incoming} pass={pass}";
			var ports = new List<string>();
			foreach ( var row in rows )
			{
				var labels = row.Descendants.OfType<Sandbox.UI.Label>().ToArray();
				var name = labels.Single( l => l.HasClass( "circuit-end-part" ) ).Text;
				if ( row.Descendants.Count( p => p.HasClass( "wire-edit" ) ) != 1 ||
					row.Descendants.Count( p => p.HasClass( "wire-disconnect" ) ) != 1 ||
					!labels.Any( l => l.HasClass( "wire-end-id" ) && l.Text == peer.WireUUID.Substring( 0, 8 ) ) ||
					(pass < 2 ? !name.Contains( peer.WireLabel ) : name.Contains( "South " ) || name.Contains( "North " )) )
					return $"FAIL endpoint controls/label incoming={incoming} pass={pass} name={name}";
				ports.Add( labels.Single( l => l.HasClass( "circuit-end-port" ) ).Text );
				rowsChecked++;
			}
			if ( incoming ? !ports.Contains( "/X" ) || !ports.Contains( "/Y" ) : ports.Any( p => p != "/A" ) )
				return "FAIL wrong endpoint ports";
			var expected = pass == 2 ? peer.CatalogId : peer.WireLabel + " [" + peer.WireUUID.Substring( 0, 8 ) + "]";
			var ends = incoming ? target.WireEnds : source.WireEnds;
			var scratch = new List<CircuitWireEnd>();
			foreach ( var port in new string[] { "X", "Y" } )
			{
				var listing = CircuitWireTool.Listing( ends, incoming ? "A" : port, incoming, scratch );
				if ( listing == null || !listing.Contains( expected + "/" + (incoming ? port : "A") ) )
					return $"FAIL HUD label incoming={incoming} pass={pass} port={port}";
				labelsChecked++;
			}
		}
	}
	if ( source.WireRevision != beforeSource || target.WireRevision != beforeTarget ) return "FAIL rename changed topology";
	result = $"PASS routes={view.Paths.Count} straight={string.Join( ",", counts )} refused=4 endpointRows={rowsChecked} hudLabels={labelsChecked} revisions=stable";
}
catch ( Exception ex ) { result = "FAIL WireDisplayEdge " + ex.Message; }
finally
{
	try
	{
		try { root?.Delete( true ); }
		catch ( Exception ex ) { result = "FAIL panel cleanup " + ex.Message; }
		foreach ( var obj in new GameObject[] { holder, downstream, upstream, pool } )
		{
			try { if ( obj.IsValid() ) obj.DestroyImmediate(); }
			catch ( Exception ex ) { result = "FAIL fixture cleanup " + ex.Message; }
		}
	}
	finally
	{
		hooks.Attach = attach;
		hooks.Detach = detach;
		if ( registry.Ids.SequenceEqual( ids ) ) registry.Revision = revision;
	}
}
if ( registry.Revision != revision || !registry.Ids.SequenceEqual( ids ) || registry.CableSegments != segments )
	return "FAIL WireDisplayEdge registry cleanup";
return result + " clean=True";
