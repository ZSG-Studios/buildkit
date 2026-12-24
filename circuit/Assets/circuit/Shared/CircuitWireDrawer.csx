/// <summary>Frame-local lines requested only by the active local Wire tool.</summary>
public static class CircuitWireDrawer
{
	public const int MaxTargets = 4096;
	public const int MaxBeamsPerFrame = 2000;

	public static Vector3 Center( GameObject root ) => CircuitWireEndpoint.Center( root );

	public static bool Straight( CircuitWireInk ink, CircuitCableView view, Guid source, int paint )
	{
		if ( !view.IsValid() ) return true;
		var routed = 0;
		foreach ( var path in view.Paths )
			if ( path is not null && path.IsLive && path.Source.GameObject.Id == source && path.Route?.Paint == paint ) routed++;
		if ( routed == 0 ) return true;
		foreach ( var entry in ink.Sources )
			if ( entry.Source == source && entry.Paint == paint )
			{
				routed -= Math.Max( 1, entry.Incoming );
				if ( routed < 0 ) return true;
			}
		return false;
	}

	// Painted rows represent individual wires. One plain row covers all straight
	// siblings from that source, even if some of its inputs have detailed paths.
	public static bool DrawIndex( CircuitWireInk ink, CircuitCableView view, int index )
	{
		if ( index < 0 || index >= ink.Sources.Count ) return false;
		if ( !view.IsValid() || view.Paths.Count == 0 ) return true;
		var row = ink.Sources[index];
		var skip = 0;
		foreach ( var path in view.Paths )
			if ( path is not null && path.IsLive && path.Source.GameObject.Id == row.Source && path.Route?.Paint == row.Paint ) skip++;
		if ( row.Incoming > 0 ) return row.Incoming > skip;
		for ( int i = 0; i < index && skip > 0; i++ )
			if ( ink.Sources[i].Source == row.Source && ink.Sources[i].Paint == row.Paint ) skip--;
		return skip == 0;
	}

	public static void DrawHeld( Scene scene, CircuitDebugCover cover = null )
	{
		if ( scene is null || scene != Game.ActiveScene || !scene.Camera.IsValid() ) return;
		CircuitDebugView.Last().Cover = cover;
		CircuitDebugView.DrawHeld( scene );
		CircuitDebugView.Last().Cover = null;
		var state = CircuitWireRegistry.State();
		var count = state.Ids.Count;
		if ( count == 0 ) return;
		var left = MaxBeamsPerFrame;
		var visits = Math.Min( count, MaxTargets );
		state.First %= count;
		for ( int i = 0; i < visits && left > 0; i++ )
		{
			var index = state.First;
			state.First = (index + 1) % count;
			var id = state.Ids[index];
			var target = CircuitWireRegistry.Find( id );
			if ( target is null || target.IsDestroyed || target.Scene != scene ) continue;
			var part = target.GetComponent<CircuitComponent>( true );
			if ( !part.IsValid() ) continue;
			if ( string.IsNullOrEmpty( part.WirePaints ) && string.IsNullOrEmpty( part.WireSources ) )
			{
				state.Ink.Remove( id );
				continue;
			}
			var end = Center( target );
			if ( !CircuitPlacement.IsFinite( end ) || !CircuitView.Near( end ) ) continue;
			if ( !state.Ink.TryGetValue( id, out var ink ) )
			{
				ink = new CircuitWireInk();
				state.Ink[id] = ink;
			}
			var routed = target.GetComponent<CircuitCableView>();
			ink.ReadTarget( part, routed );
			// Keep all of a target's inputs together. Resume here only on a later held call.
			if ( ink.Sources.Count > left ) { state.First = index; break; }
			for ( int row = 0; row < ink.Sources.Count; row++ )
			{
				var wire = ink.Sources[row];
				left--;
				var source = CircuitWireRegistry.Find( wire.Source );
				if ( source is null || source.IsDestroyed || source.Scene != scene ) continue;
				if ( !DrawIndex( ink, routed, row ) ) continue;
				var start = Center( source );
				CircuitWireLine.Draw( scene, start, end, wire.Paint );
			}
		}
	}
}
