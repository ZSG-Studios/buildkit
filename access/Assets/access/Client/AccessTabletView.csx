using Sandbox.UI;

/// <summary>One private display on the held model. Providers supply only the visible page.</summary>
public sealed class AccessTabletView : Component
{
	public const int PageSize = 2;
	GameObject surface;
	Sandbox.WorldPanel display;
	Panel body;
	Label heading;
	Panel nextHint;
	readonly List<Label> channels = new();
	Label hint;
	Label empty;
	readonly List<Panel> cards = new();
	readonly List<Panel> images = new();
	readonly List<Label> names = new();
	readonly List<Label> offline = new();
	readonly List<Texture> pictures = new();
	bool viewing;
	int page;
	int lastCount = -1;
	int lastPage = -1;
	bool standby;
	string cameraText;
	string pageText;
	string zoomText;

	public static int Pages( int count ) => count <= 0 ? 0 : 1 + (count - 1) / PageSize;
	public static int Advance( int current, int delta, int count )
	{
		var pages = Pages( count );
		if ( pages < 2 ) return 0;
		current = Math.Clamp( current, 0, pages - 1 );
		if ( delta > 0 ) return (current + 1) % pages;
		if ( delta < 0 ) return current == 0 ? pages - 1 : current - 1;
		return current;
	}

	void Open()
	{
		surface = new GameObject( false, "Access tablet display" );
		surface.NetworkMode = NetworkMode.Never;
		surface.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		surface.Tags.Add( "firstperson" );
		surface.Tags.Add( "circuit_monitor_surface" );
		surface.Parent = GameObject;
		surface.LocalPosition = new Vector3( -0.42f, 0, 0 );
		surface.LocalRotation = Rotation.FromYaw( 180f );
		surface.LocalScale = Vector3.One * 0.125f;
		display = surface.AddComponent<Sandbox.WorldPanel>();
		display.RenderOptions.Game = false;
		display.RenderOptions.Overlay = true;
		// World panels draw at UI scale 2: twice the pixels at half the size gives the styles 800x450.
		display.PanelSize = new Vector2( 1600, 900 );
		display.Billboard = Sandbox.TextRenderer.BillboardMode.None;
		display.InteractionRange = 0f;
		surface.Enabled = true;
		body = display.GetPanel().AddChild<Panel>( "access-tablet" );
		body.StyleSheet.Load( "/access/Client/AccessTabletView.scss" );
		cameraText = AccessDisplay.Phrase( "#access.tablet.camera", "Camera" );
		pageText = AccessDisplay.Phrase( "#access.tablet.page", "Page" );
		zoomText = AccessDisplay.Phrase( "#access.tablet.zoom", "Hold to view cameras" );
		var header = body.AddChild<Panel>( "at-header" );
		header.AddChild<IconPanel>( "at-icon" ).Text = "videocam";
		header.AddChild<Label>( "at-title" ).Text = AccessDisplay.Phrase( "#access.tablet.feeds", "Camera feeds" );
		heading = header.AddChild<Label>( "at-head" );
		empty = body.AddChild<Label>( "at-empty" );
		standby = false;
		var grid = body.AddChild<Panel>( "at-grid" );
		for ( int i = 0; i < PageSize; i++ )
		{
			var card = grid.AddChild<Panel>( "at-card" );
			cards.Add( card );
			var frame = card.AddChild<Panel>( "at-frame" );
			var label = frame.AddChild<Label>( "at-offline" );
			label.Text = AccessDisplay.Phrase( "#access.tablet.offline", "Offline" );
			offline.Add( label );
			images.Add( frame.AddChild<Panel>( "at-image" ) );
			pictures.Add( null );
			var line = card.AddChild<Panel>( "at-line" );
			channels.Add( line.AddChild<Label>( "at-channel" ) );
			var caption = line.AddChild<Label>( "at-caption" );
			caption.Tokenize = false;
			names.Add( caption );
		}
		var footer = body.AddChild<Panel>( "at-footer" );
		footer.AddChild<InputHint>( "at-key" ).Action = "attack1";
		hint = footer.AddChild<Label>( "at-hint" );
		nextHint = footer.AddChild<Panel>( "at-next" );
		nextHint.AddChild<InputHint>( "at-key" ).Action = "attack2";
		nextHint.AddChild<Label>( "at-hint" ).Text = AccessDisplay.Phrase( "#access.tablet.next", "Next page" );
	}

	public void Show( bool focused, int pageDelta )
	{
		if ( !Active || Scene != Game.ActiveScene || !Scene.Camera.IsValid() || Connection.Local == null ||
			!AccessGameItems.Allows( "tablet" ) || Scene.Camera.RenderExcludeTags.Has( "firstperson" ) )
		{
			Hide();
			return;
		}
		try
		{
			if ( !surface.IsValid() || !display.IsValid() ) { Hide(); Open(); }
			if ( !focused )
			{
				if ( standby ) return;
				standby = true;
				lastCount = -1;
				heading.Text = "";
				hint.Text = zoomText;
				nextHint.Style.Display = DisplayMode.None;
				empty.Text = AccessDisplay.Phrase( "#access.tablet.standby", "Standby" );
				empty.Style.Display = DisplayMode.Flex;
				for ( int i = 0; i < PageSize; i++ )
				{
					cards[i].Style.Display = DisplayMode.None;
					names[i].Text = "";
					Bind( i, null );
				}
				ReleaseFeeds();
				return;
			}
			standby = false;
			// Read every frame: a script reload ends functions that are kept.
			var hooks = AccessTabletHooks.State();
			var count = hooks.Ready() ? Math.Max( 0, hooks.Count() ) : 0;
			if ( count == 0 ) ReleaseFeeds();
			page = Advance( page, pageDelta, count );
			var visible = Math.Min( PageSize, count - page * PageSize );
			if ( lastPage != page || lastCount != count )
			{
				lastPage = page;
				lastCount = count;
				empty.Text = AccessDisplay.Phrase( "#access.tablet.empty", "No feeds available. Check your cameras and camera provider." );
				body.SetClass( "at-single", visible == 1 );
				empty.Style.Display = count == 0 ? DisplayMode.Flex : DisplayMode.None;
				heading.Text = count == 0 ? "" : $"{pageText} {page + 1} / {Pages( count )}";
				hint.Text = AccessDisplay.Phrase( "#access.tablet.lower", "Release to lower" );
				nextHint.Style.Display = count > PageSize ? DisplayMode.Flex : DisplayMode.None;
				for ( int index = 0; index < channels.Count; index++ )
				{
					var number = page * PageSize + index + 1;
					channels[index].Text = number < 10 ? "0" + number : number.ToString();
				}
			}
			if ( count > 0 ) viewing = true;
			for ( int i = 0; i < PageSize; i++ )
			{
				// Also ask for an empty trailing slot so a previous two-feed page retires both captures.
				var image = count > 0 ? hooks.Picture( this, page, i ) : null;
				cards[i].Style.Display = i < visible ? DisplayMode.Flex : DisplayMode.None;
				if ( i >= visible ) { Bind( i, null ); continue; }
				var caption = hooks.Caption( page, i ) ?? "";
				names[i].Text = caption.StartsWith( "#" ) ? cameraText + "  " + caption : caption;
				Bind( i, image );
			}
		}
		catch
		{
			Hide();
			throw;
		}
	}

	void Bind( int index, Texture texture )
	{
		if ( pictures[index] != texture )
		{
			images[index].Style.BackgroundImage = texture;
			pictures[index] = texture;
		}
		cards[index].SetClass( "at-down", texture == null );
		images[index].Style.Display = texture == null ? DisplayMode.None : DisplayMode.Flex;
		offline[index].Style.Display = texture == null ? DisplayMode.Flex : DisplayMode.None;
	}

	void ReleaseFeeds()
	{
		if ( !viewing ) return;
		viewing = false;
		var hooks = AccessTabletHooks.State();
		if ( hooks.Ready() ) hooks.Close( this );
	}

	public void Hide()
	{
		if ( surface.IsValid() && !surface.IsDestroyed )
		{
			surface.Enabled = false;
			surface.Destroy();
		}
		surface = null;
		display = null;
		body = null;
		heading = null;
		empty = null;
		hint = null;
		nextHint = null;
		channels.Clear();
		cards.Clear();
		images.Clear();
		names.Clear();
		offline.Clear();
		pictures.Clear();
		page = 0;
		lastCount = -1;
		ReleaseFeeds();
	}

	protected override void OnDisabled() => Hide();
	protected override void OnDestroy() => Hide();
}
