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

	// What wires show in place of the owner's values (see SignWired). Synced for everyone, late joiners
	// included, and never saved: the owner's own values are untouched.

	/// <summary>The design to draw while text, colour, size or brightness is wired; otherwise empty.</summary>
	[Sync( SyncFlags.FromHost )]
	public string WiredDesign { get; set; }

	/// <summary>0: <see cref="Shown"/> decides; 1: wired on; 2: wired off.</summary>
	[Sync( SyncFlags.FromHost )]
	public int WiredShown { get; set; }

	[Sync( SyncFlags.FromHost )]
	public bool HasWiredNumber { get; set; }

	[Sync( SyncFlags.FromHost )]
	public float WiredNumber { get; set; }

	/// <summary>How fast scrolling lines run; 1 unwired, negative runs backwards.</summary>
	[Sync( SyncFlags.FromHost )]
	public float ScrollRate { get; set; } = 1f;

	/// <summary>Host only: what is wired now, and whether the design still waits for the rate limit.</summary>
	public SignWired Wired { get; set; }
	public bool WirePending { get; set; }
	public float WireRetry { get; set; }

	public bool Visible() => WiredShown == 0 ? Shown : WiredShown == 1;

	public float ShownNumber() => HasWiredNumber ? WiredNumber : Number;

	/// <summary>The design string being drawn: the wired one, else the owner's.</summary>
	public string ShowingJson() => string.IsNullOrEmpty( WiredDesign ) ? Design : WiredDesign;

	string shownFrom;
	SignDesign shownDesign;

	/// <summary>What is drawn. <see cref="Current"/> stays the owner's, which the tool copies and edits.</summary>
	public SignDesign Showing()
	{
		if ( string.IsNullOrEmpty( WiredDesign ) ) return Current();
		if ( shownFrom != WiredDesign )
		{
			shownFrom = WiredDesign;
			shownDesign = SignDesign.Read( WiredDesign );
		}
		return shownDesign;
	}

	/// <summary>The lines being drawn, joined, placeholders as written.</summary>
	public string ShowingText() => Showing() is { } design ? string.Join( "\n", design.Lines.Select( line => line.Text ) ) : "";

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
		SignCircuitLoader.Poll();
	}

	/// <summary>Sizes the collider to the design. Every machine works out the same box.</summary>
	public void Fit()
	{
		var design = Showing();
		var box = GetComponent<BoxCollider>();
		if ( design is null || !box.IsValid() ) return;

		var size = SignLayout.Size( design );
		var scale = new Vector3( SignLayout.HalfDepth * 2f, size.x, size.y );
		if ( box.Scale != scale ) box.Scale = scale;
	}

	protected override void OnUpdate()
	{
		SignCircuitLoader.Poll();
		if ( WirePending && Networking.IsHost ) SignHost.Hooks().Tick( this );

		var design = Showing();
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

		if ( !Visible() )
		{
			view?.Close();
			return;
		}

		view ??= new SignView();
		view.Draw( GameObject, WorldTransform, design, ShowingJson(), this, null );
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
