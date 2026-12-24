using Sandbox.UI;

/// <summary>Measure the real Wire world panel after layout without moving the camera or taking input.</summary>
public sealed class CircuitWireHoverTests
{
	static readonly CircuitWireHoverTests test = new();
	readonly CircuitPortMarkers overlay = new();
	readonly CircuitPortCardLayout layout = new();
	readonly List<CircuitPortMarker> markers = new();
	readonly HashSet<GameObject> previous = new();
	readonly string longId = new string( 'W', 64 );
	GameObject root;
	Sandbox.WorldPanel world;
	Vector3 eye;
	int phase, frames;

	public static string Advance()
	{
		var result = "";
		try
		{
			result = test.Step();
			return result;
		}
		finally
		{
			if ( result != "WAIT" ) Cleanup();
		}
	}

	public static string Cleanup()
	{
		test.overlay.Close();
		test.markers.Clear();
		test.previous.Clear();
		test.root = null;
		test.world = null;
		test.phase = test.frames = 0;
		return "";
	}

	string Step()
	{
		if ( CircuitPortMarkers.NameAt( "Out", 3f ) != "Out" ) return "a short port name moved";
		if ( CircuitPortMarkers.NameAt( "abcdefghijklmnopqrst", 0f ) != "abcdefghijklmn" ||
			CircuitPortMarkers.NameAt( "abcdefghijklmnopqrst", 1f ) != "fghijklmnopqrs" ) return "a long port name did not scroll";
		if ( phase == 0 )
		{
			var scene = Game.ActiveScene;
			var camera = scene?.Camera;
			if ( !Game.IsPlaying || !Networking.IsHost || !camera.IsValid() ) return "Wire hover requires a disposable Play host and camera";
			foreach ( var item in scene.GetAllObjects( true ).Where( item => item.Name == "circuit_port_cards" ) )
				previous.Add( item );
			eye = camera.WorldPosition;
			var view = camera.WorldRotation;
			markers.Add( new CircuitPortMarker { Port = new CircuitPort( longId, CircuitType.Number, true, false ),
				Wired = true, Colour = CircuitPortMarkers.Glow } );
			markers.Add( new CircuitPortMarker { Port = new CircuitPort( "Out", CircuitType.Number, false, false ),
				Colour = CircuitPortMarkers.Glow } );
			layout.Place( markers, eye + view.Forward * 96f, 4f, eye, view.Up );
			overlay.Draw( markers, true, markers[0].Port, layout );
			root = scene.GetAllObjects( true ).FirstOrDefault( item => item.Name == "circuit_port_cards" && !previous.Contains( item ) );
			world = root?.GetComponent<Sandbox.WorldPanel>();
			if ( !world.IsValid() ) return "missing dedicated hover fixture world panel";
			phase = 1;
			return "WAIT";
		}

		if ( !world.IsValid() || !root.Enabled ) return "hover fixture panel was retired early";
		if ( ++frames > 120 ) return $"hover layout did not settle at phase {phase}";
		var body = world.GetPanel().Descendants.FirstOrDefault( child => child.HasClass( "wire-float" ) );
		var labels = body?.Descendants.OfType<Label>().Where( label => label.HasClass( "wire-port-id" ) ).ToList();
		if ( labels is null || labels.Count != 2 ) return "WAIT";
		var longName = labels.FirstOrDefault( label => label.Text != "Out" );
		var shortName = labels.FirstOrDefault( label => label.Text == "Out" );
		if ( longName is null || shortName is null || longName.Text.Length != CircuitPortMarkers.NameWindow ||
			longName.Text.Any( c => c != 'W' && c != ' ' ) ) return "the long port ID is not a scrolling window of itself";
		if ( longName.Box.Rect.Width <= 0 || longName.Box.Rect.Height <= 0 || shortName.Box.Rect.Height <= 0 ) return "WAIT";
		var card = longName.Parent;
		var link = card.Descendants.OfType<IconPanel>().FirstOrDefault( icon => icon.HasClass( "wire-linked" ) );
		if ( link is null || link.Box.Rect.Width <= 0 || longName.ComputedStyle is null ) return "WAIT";
		if ( !CheckFootprint() || !CheckPick() ) return "density changed the world footprint or card picking";
		if ( phase == 1 )
		{
			if ( !card.HasClass( "hot" ) || !card.HasClass( "linked" ) || link.Opacity <= 0 || longName.Opacity <= 0 ||
				longName.ComputedStyle.TextOverflow == TextOverflow.Ellipsis || longName.ComputedStyle.TextOverflow == TextOverflow.Clip ||
				longName.ComputedStyle.WhiteSpace != WhiteSpace.NoWrap ||
				longName.Box.Rect.Height > shortName.Box.Rect.Height + 4 || !Inside( longName.Box.Rect, card.Box.Rect ) ||
				longName.Box.Rect.Right > link.Box.Rect.Left + 1 || Math.Abs( link.Box.Rect.Width / link.ScaleToScreen - 20f ) > 1f )
				return "long hovered port did not scroll on one line inside its linked card with the 20 px icon clear";
			overlay.Draw( markers, false, markers[0].Port, layout );
			phase = 2;
			return "WAIT";
		}
		if ( !body.HasClass( "compact" ) || shortName.Opacity > 0.01f ) return "compact mode did not hide the unhovered name";
		if ( link.Opacity <= 0 || !card.HasClass( "hot" ) || !card.HasClass( "linked" ) )
			return "compact mode lost the linked or hovered state";
		return "";
	}

	bool CheckFootprint()
	{
		var density = CircuitPortMarkers.Density;
		var width = layout.Columns * CircuitPortCardLayout.CellWidth;
		var height = layout.Rows * CircuitPortCardLayout.CellHeight;
		return density == 2f && Math.Abs( world.PanelSize.x - width * density ) < 0.01f &&
			Math.Abs( world.PanelSize.y - height * density ) < 0.01f &&
			Math.Abs( root.WorldScale.x * density - layout.Unit * 20f ) < 0.001f &&
			root.WorldPosition.Distance( layout.Centre ) < 0.01f &&
			world.RenderOptions.Overlay && !world.RenderOptions.Game && world.InteractionRange == 0f;
	}

	bool CheckPick() => markers.All( marker =>
		layout.Pick( markers, new Ray( eye, (marker.Position - eye).Normal ) ) == marker );

	static bool Inside( Rect inner, Rect outer ) => inner.Left >= outer.Left - 1 && inner.Right <= outer.Right + 1 &&
		inner.Top >= outer.Top - 1 && inner.Bottom <= outer.Bottom + 1;
}
