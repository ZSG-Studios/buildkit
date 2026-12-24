/// <summary>
/// A placed text screen. Its whole state is in properties, so Sandbox duplication, saves and
/// Buildkit Blueprint carry it. The host owns the values; each client draws its own copy.
/// </summary>
[Title( "#sign.screen.title" )]
[Icon( "subtitles" )]
public sealed class SignScreen : Component
{
	/// <summary>The design JSON (see <see cref="SignDesign"/>).</summary>
	[Property, Hide, Sync( SyncFlags.FromHost )]
	public string Design { get; set; }

	/// <summary>Whether the screen is drawn. Wire it to show or hide the screen.</summary>
	[Property, Hide, Sync( SyncFlags.FromHost ), SignalInput.Bool( Name = "#sign.signal.shown", Default = true )]
	public bool Shown { get; set; } = true;

	/// <summary>The value of the {number} placeholder.</summary>
	[Property, Hide, Sync( SyncFlags.FromHost ), SignalInput.Analog( Name = "#sign.signal.number" )]
	public float Number { get; set; }

	/// <summary>The host's time of day, sent only while a line shows {time}.</summary>
	[Sync( SyncFlags.FromHost )]
	public int ClockSeconds { get; set; }

	/// <summary>The host's limit on characters a line shows after placeholders (0: the hard cap).</summary>
	[Sync( SyncFlags.FromHost )]
	public int ShownChars { get; set; }

	/// <summary>What {web} shows. Null without the Sandbox Extender, where {web} stays as typed.</summary>
	[Sync( SyncFlags.FromHost )]
	public string WebText { get; set; }

	/// <summary>Whether someone other than the host chose the address.</summary>
	[Property, Hide, Sync( SyncFlags.FromHost )]
	public bool WebByGuest { get; set; }

	/// <summary>Flips <see cref="Shown"/> when its signal turns on.</summary>
	[SignalInput( Id = "Toggle" ), Title( "#sign.signal.toggle" )]
	public void ToggleShown()
	{
		if ( !IsProxy ) Shown = !Shown;
	}

	/// <summary>Set by the host once it has checked this screen.</summary>
	public bool Admitted { get; set; }

	string parsedFrom;
	SignDesign parsed;
	SignView view;

	/// <summary>The clamped design, or null when the saved string isn't one.</summary>
	public SignDesign Current()
	{
		if ( parsedFrom == Design ) return parsed;
		parsedFrom = Design;
		parsed = SignDesign.Read( Design );
		return parsed;
	}

	protected override void OnStart()
	{
		if ( Networking.IsHost ) SignHost.Hooks().Arrived( this );
		if ( !GameObject.IsDestroyed ) Fit();
		// Last: code after a load may still run in the old script generation.
		SignExtenderLoader.Load();
	}

	/// <summary>Sizes the collider to the design. Every machine works out the same box.</summary>
	public void Fit()
	{
		var design = Current();
		var box = GetComponent<BoxCollider>();
		if ( design is null || !box.IsValid() ) return;

		var size = SignLayout.Size( design );
		var scale = new Vector3( SignLayout.HalfDepth * 2f, size.x, size.y );
		if ( box.Scale != scale ) box.Scale = scale;
	}

	protected override void OnUpdate()
	{
		var design = Current();
		if ( design is null )
		{
			view?.Close();
			return;
		}

		Fit();

		if ( Networking.IsHost && design.Uses( "{time}" ) )
		{
			var seconds = (int)DateTime.Now.TimeOfDay.TotalSeconds;
			if ( seconds / 60 != ClockSeconds / 60 ) ClockSeconds = seconds;
		}

		if ( Networking.IsHost && SignWeb.Hooks().Source is { } web && design.Web.Length > 0 && design.Uses( "{web}" ) )
			WebText = web.Read( this, design.Web );

		if ( !Shown )
		{
			view?.Close();
			return;
		}

		view ??= new SignView();
		view.Draw( GameObject, WorldTransform, design, Design, this, null );
	}

	protected override void OnDisabled()
	{
		view?.Close();
	}

	protected override void OnDestroy()
	{
		view?.Close();
		if ( Admitted && Networking.IsHost ) SignHost.Hooks().Removed( this );
	}
}
