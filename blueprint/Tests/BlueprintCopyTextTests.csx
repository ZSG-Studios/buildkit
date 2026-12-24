using Sandbox.UI;

/// <summary>
/// Clicks Copy text in a mounted browser: the offer must take focus and answer Ctrl+C with the whole saved
/// blueprint, without laying it out. Runs on a library of its own.
/// </summary>
public sealed class BlueprintCopyTextTests
{
	const string Root = "blueprint/__buildkit_copy_tests__";
	static readonly BlueprintCopyTextTests fixture = new();
	public static string Run() => fixture.Next();
	public static string Cleanup() => fixture.Reset();

	GameObject holder;
	GameObject screenObject;
	Panel body;
	string expected;
	int frames;

	string Next()
	{
		if ( body is null ) return Start();
		var offer = body.Descendants.OfType<BlueprintCopyField>().FirstOrDefault();
		if ( offer is not null && offer.HasFocus && offer.GetClipboardValue( false ) == expected &&
			!offer.Descendants.OfType<Label>().Any( x => x.Text == expected ) ) return "";
		var found = offer is not null;
		return ++frames < 60 ? "WAIT" : $"Copy text left nothing to copy (offer shown: {found})";
	}

	string Start()
	{
		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() ) return "no local player";
		holder = new GameObject( player.GameObject, true, "blueprint_test_copy_tool" );
		var tool = holder.AddComponent<BlueprintTool>( false );
		var library = new BlueprintLibrary( Root );
		var world = new BlueprintTestWorld( 0 );
		try
		{
			var origin = new Transform( world.Base );
			var text = BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { world.Prop( Vector3.Zero ) }, origin ), origin );
			var problem = library.Save( "", "car", text );
			if ( problem is not null ) return problem;
		}
		finally { world.Clean(); }

		expected = library.Load( "", "car" );
		screenObject = new GameObject( true, "blueprint_test_copy_screen" );
		screenObject.NetworkMode = NetworkMode.Never;
		screenObject.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		body = screenObject.AddComponent<ScreenPanel>().GetPanel().AddChild<Panel>();
		body.Style.Width = Length.Pixels( 325 );
		body.Style.Height = Length.Percent( 100 );
		body.Style.FlexDirection = FlexDirection.Column;
		var browser = BlueprintBrowser.Build( body, tool, Root );
		browser.Select( "car" );
		var button = browser.Descendants.OfType<UIButton>().FirstOrDefault( x => x.Icon == "content_copy" );
		if ( button is null ) return "no Copy text button";
		button.CreateEvent( new MousePanelEvent( "onclick", button, "mouseleft" ) );
		return "WAIT";
	}

	string Reset()
	{
		if ( body is not null ) body.Delete( true );
		if ( screenObject.IsValid() ) screenObject.Destroy();
		if ( holder.IsValid() ) holder.Destroy();
		if ( FileSystem.Data.DirectoryExists( Root ) ) FileSystem.Data.DeleteDirectory( Root, true );
		body = null;
		screenObject = null;
		holder = null;
		frames = 0;
		return "";
	}
}
