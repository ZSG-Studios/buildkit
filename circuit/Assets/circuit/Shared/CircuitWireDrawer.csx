/// <summary>Frame-local lines requested only by the active local Wire tool.</summary>
public static class CircuitWireDrawer
{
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
		if ( CircuitWireRegistry.State().Ids.Count > 0 ) CircuitWireScene.Ensure( scene ).DrawThin();
	}
}
