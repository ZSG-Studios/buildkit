using Sandbox.UI;

/// <summary>
/// The part of the screen the Wire tool's port cards may use: under the tool's title, key hints
/// and readout, and beside the open tool menu.
/// </summary>
public sealed class CircuitCardWindow
{
	// Room for a name row and a two-line readout. The readout changes with the port under the
	// crosshair, so its space is kept free all the time and the cards never move because of it.
	const float StatusRoom = 78f;
	const float Margin = 8f;

	ToolsMenu menu;
	CircuitComponent lastPart;
	Vector2 lastScreen;
	float lastScale;
	float lowest;

	/// <summary>The spawn menu covers the world and takes every click, so no cards show behind it.</summary>
	public static bool Covered() => SpawnMenuHost.IsOpen && !InspectCursor.IsOpen;

	public CircuitCardArea Read( CameraComponent view, CircuitComponent part )
	{
		var screen = Screen.Size;
		if ( !view.IsValid() || screen.x < 1f || screen.y < 1f ) return null;

		var info = view.Scene.GetAllComponents<ToolInfoPanel>().FirstOrDefault( x => x.Panel.IsValid() )?.Panel;
		var scale = info?.ScaleToScreen ?? screen.y / 1080f;
		// A longer wire list may push the cards down once per part, never back up under the crosshair.
		if ( part != lastPart || screen != lastScreen || scale != lastScale ) lowest = 0f;
		lastPart = part;
		lastScreen = screen;
		lastScale = scale;
		if ( info is not null )
			foreach ( var row in info.Children )
				if ( row.IsVisible ) lowest = Math.Max( lowest, row.Box.Rect.Bottom + (row.HasClass( "status" ) ? 0f : StatusRoom * scale) );

		var gap = Margin * scale;
		var right = screen.x;
		if ( InspectCursor.IsOpen && Menu( view.Scene ) is { } open && open.Box.Rect.Width > 1f )
			right = Math.Min( right, open.Box.Rect.Left );
		return CircuitCardArea.Of( view, new Rect( gap, lowest + gap, right - gap * 2f, screen.y - lowest - gap * 2f ), !InspectCursor.IsOpen );
	}

	ToolsMenu Menu( Scene scene )
	{
		if ( !menu.IsValid() ) menu = scene.Get<SpawnMenuHost>()?.Panel?.Descendants.OfType<ToolsMenu>().FirstOrDefault();
		return menu.IsValid() ? menu : null;
	}
}
