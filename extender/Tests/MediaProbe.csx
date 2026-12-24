// For proof in game, on a listen host with a player: type
//   extender_web_allow "probe example.com"
//   extender_web_allow "probe *.example.com"
// add MediaProbe to a GameObject, and call Report(): "" means the page and the player opened. Then look at the screen.
// It is a script so the script compiler also shows that these engine classes are within a script's reach.
using Sandbox;
using Sandbox.UI;
using Buildkit.Extender;

public sealed class MediaProbe : PanelComponent
{
	[Property] public string PageUrl { get; set; } = "https://example.com/";
	[Property] public string MediaUrl { get; set; }

	private WebPanel _page;
	private VideoPlayer _video;
	private StreamedAudio _audio;

	protected override void OnEnabled()
	{
		base.OnEnabled();
		var world = GameObject.Components.GetOrCreate<Sandbox.WorldPanel>();
		world.InteractionRange = 150;
		Scene.Camera.GameObject.Components.GetOrCreate<Sandbox.WorldInput>().LeftMouseAction = "use";

		if ( MediaUrl is null || Media.Refusal( "probe", MediaUrl ) is not null ) return;

		_video = new VideoPlayer();
		_video.Audio.ListenLocal = false;
		_video.Play( MediaUrl );

		_audio = Media.Audio( "probe", MediaUrl );
		if ( _audio is null ) return;

		_audio.Position = WorldPosition;
		_audio.Volume = 0.5f;
		_audio.Distance = 800;
	}

	protected override void OnUpdate()
	{
		_video?.Present();

		if ( _page.IsValid() || !Panel.IsValid() || Media.Refusal( "probe", PageUrl ) is not null ) return;

		Panel.Style.Width = Length.Percent( 100 );
		Panel.Style.Height = Length.Percent( 100 );
		_page = Panel.AddChild<WebPanel>();
		_page.Style.Width = Length.Percent( 100 );
		_page.Style.Height = Length.Percent( 100 );
		_page.Style.PointerEvents = PointerEvents.All;
		_page.Url = PageUrl;
	}

	public string Report()
	{
		var failures = "";
		if ( !_page.IsValid() || Media.Controls( _page )?.Title is null ) failures += "no page. ";
		if ( MediaUrl is not null && (_video is null || _video.Width == 0) && _audio?.IsOpen != true ) failures += "nothing plays. ";
		return failures;
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		_video?.Dispose();
		_audio?.Dispose();
	}
}
