//
// Host only: this file runs on the host and is never sent to clients.
// Every Sign rule and action is decided here. Startup code below plugs it into SignHost.
//

SignHost.Hooks().Host = new SignHostAdapter();

/// <summary>Hands shared code's calls to <see cref="SignServerHost"/>.</summary>
public sealed class SignHostAdapter : SignHostApi
{
	public override SignResult Place( SignRequest request ) => SignServerHost.Place( request );

	public override SignResult Update( SignRequest request ) => SignServerHost.Update( request );

	public override void Arrived( SignScreen screen ) => SignServerHost.Arrived( screen );

	public override void Removed( SignScreen screen ) => SignServerHost.Removed( screen );

	public override void Wire( SignScreen screen, SignWired wired ) => SignServerHost.Wire( screen, wired );

	public override void Tick( SignScreen screen ) => SignServerHost.Tick( screen );
}

/// <summary>The host side of Sign: checks each action against the rules, then does it.</summary>
public static class SignServerHost
{
	/// <summary>How far from the player a placement point may be.</summary>
	public const float MaxReach = 4200f;
	/// <summary>How far the host's own trace may end from the point a client named.</summary>
	public const float SurfaceTolerance = 8f;

	static readonly SignPolicy policy = new();

	/// <summary>Sign's limits. Change the values to set the rules for this server.</summary>
	public static SignPolicy Policy() => policy;

	/// <summary>Places a screen, or says why not.</summary>
	public static SignResult Place( SignRequest request )
	{
		var refusal = Admit( request, out var design );
		if ( refusal is not null ) return refusal;

		var target = request.Target;
		if ( target.IsDestroyed || (target.Root.Flags & GameObjectFlags.NotSaved) != 0 && !ToolMode.IsWorldObject( target ) )
			return SignResult.Refuse( "sign.refuse.no_target" );
		if ( !Finite( request.Position ) || !Finite( request.Normal ) || !Finite( request.ViewForward ) || request.Normal.LengthSquared < 0.5f )
			return SignResult.Refuse( "sign.refuse.no_target" );
		if ( request.Position.Distance( target.WorldPosition ) > 100000f )
			return SignResult.Refuse( "sign.refuse.no_target" );
		var player = Player.FindForConnection( request.Caller );
		if ( !player.IsValid() || player.WorldPosition.Distance( request.Position ) > MaxReach )
			return SignResult.Refuse( "sign.refuse.no_target" );
		// Never on a player, and never onto another screen.
		if ( target.Components.Get<Player>( FindMode.EverythingInSelfAndAncestors ).IsValid() || SignTool.Find( target ).IsValid() )
			return SignResult.Refuse( "sign.refuse.no_target" );
		if ( !OnSurface( player, target, request.Position, out var normal ) )
			return SignResult.Refuse( "sign.refuse.no_target" );
		if ( !OwnableExtensions.HasAccess( target, request.Caller ) )
			return SignResult.Refuse( "sign.refuse.not_yours" );
		if ( !SignBuildGuard.Allows( request.Caller, target, false ) )
			return SignResult.Refuse( "sign.refuse.not_yours" );

		if ( policy.MaxScreensPerPlayer > 0 && CountFor( request.Caller.Id ) >= policy.MaxScreensPerPlayer )
			return SignResult.Limit( "sign.refuse.limit", policy.MaxScreensPerPlayer );
		if ( policy.MaxScreensServer > 0 && All().Count >= policy.MaxScreensServer )
			return SignResult.Limit( "sign.refuse.server_total", policy.MaxScreensServer );

		var weldTo = WeldTarget( target );
		var go = Spawn( request.Caller, design, SignLayout.Pose( request.Position, normal, request.ViewForward ), weldTo );
		var screen = go.GetComponent<SignScreen>();
		Log.Info( $"sign: {Who( request.Caller )} placed screen {go.Id} \"{Summary( design )}\"{(weldTo is null ? "" : " on " + weldTo.Name)}" );
		screen.Admitted = true;
		return SignResult.Done( go );
	}

	// The client names the target and the point, so the host looks for itself: from the player's eye
	// the point must be on the surface of that target. The screen faces the way the host's trace says
	// that surface does. A point snapped onto an edge can be missed by a ray, so it is tried again
	// aimed just inside.
	static bool OnSurface( Player player, GameObject target, Vector3 point, out Vector3 normal )
	{
		var eye = player.EyeTransform.Position;
		var inward = (target.WorldPosition - point).Normal;
		for ( var attempt = 0; attempt < 2; attempt++ )
		{
			var aim = attempt == 0 ? point : point + inward * 2f;
			var trace = Game.ActiveScene.Trace.Ray( eye, aim + (aim - eye).Normal * SurfaceTolerance )
				.IgnoreGameObjectHierarchy( player.GameObject )
				.WithoutTags( "player", "sign_screen" )
				.Run();
			if ( !trace.Hit || trace.GameObject != target || trace.HitPosition.Distance( point ) > SurfaceTolerance ) continue;
			normal = trace.Normal;
			return true;
		}
		normal = default;
		return false;
	}

	/// <summary>Writes a new design onto an existing screen, or says why not.</summary>
	public static SignResult Update( SignRequest request )
	{
		var refusal = Admit( request, out var design );
		if ( refusal is not null ) return refusal;

		var screen = SignTool.Find( request.Target );
		if ( !screen.IsValid() || (screen.GameObject.Root.Flags & GameObjectFlags.NotSaved) != 0 )
			return SignResult.Refuse( "sign.refuse.no_screen" );
		if ( !OwnableExtensions.HasAccess( screen.GameObject, request.Caller ) || !SignBuildGuard.Allows( request.Caller, screen.GameObject, false ) )
			return SignResult.Refuse( "sign.refuse.not_yours" );

		screen.Design = design.Write();
		screen.ShownChars = policy.MaxShownChars;
		// Wires keep their say over the new design; the edit has already paid for this write.
		WriteWired( screen, true );
		screen.Fit();
		Log.Info( $"sign: {Who( request.Caller )} edited screen {screen.GameObject.Id} \"{Summary( design )}\"" );
		return SignResult.Done( screen.GameObject );
	}

	/// <summary>
	/// Shows what wires deliver. Shown, the number and the scroll speed are plain values and go at once; text,
	/// colour, size and brightness are held to the same line length, size limits and rate as typed text.
	/// </summary>
	public static void Wire( SignScreen screen, SignWired wired )
	{
		if ( !screen.IsValid() || !screen.Admitted ) return;
		if ( wired is not null && wired.Empty() ) wired = null;
		if ( SignWired.Same( screen.Wired, wired ) ) return;

		screen.Wired = wired;
		screen.WiredShown = wired?.Shown is { } shown ? (shown ? 1 : 2) : 0;
		screen.HasWiredNumber = wired?.Number is { } number && float.IsFinite( number );
		screen.WiredNumber = screen.HasWiredNumber ? wired.Number.Value : 0f;
		screen.ScrollRate = wired?.Scroll ?? 1f;
		WriteWired( screen, false );
	}

	/// <summary>Writes a wired design that waited for the rate limit; only the latest one is kept.</summary>
	public static void Tick( SignScreen screen )
	{
		if ( !screen.IsValid() || !screen.WirePending ) return;
		if ( Time.Now < screen.WireRetry && screen.WireRetry - Time.Now <= 0.1f ) return;
		WriteWired( screen, false );
	}

	static void WriteWired( SignScreen screen, bool paid )
	{
		var design = SignWired.Apply( SignDesign.Read( screen.Design ), screen.Wired, policy.MaxCharsPerLine );
		if ( design is not null ) Cap( design );
		var json = design?.Write() ?? "";
		screen.WirePending = false;
		if ( json == (screen.WiredDesign ?? "") ) return;

		// The owner's own design comes back at once.
		if ( json.Length > 0 && !paid && !SignRate.TryWired( OwnerOf( screen ), Time.Now, policy.MaxRequestsPerSecond ) )
		{
			screen.WirePending = true;
			screen.WireRetry = Time.Now + 0.1f;
			return;
		}

		screen.WiredDesign = json;
		screen.ShownChars = policy.MaxShownChars;
		screen.Fit();
	}

	// The checks shared by place and update: rate first, so a flood costs a list check each.
	static SignResult Admit( SignRequest request, out SignDesign design )
	{
		design = null;
		if ( request?.Caller is null || !SignGameItems.Allows( "sign" ) ) return SignResult.Refuse( "sign.refuse.unavailable" );
		if ( !SignRate.TryRequest( request.Caller.Id, Time.Now, policy.MaxRequestsPerSecond ) )
			return SignResult.Limit( "sign.refuse.rate", policy.MaxRequestsPerSecond );
		if ( !request.Target.IsValid() ) return SignResult.Refuse( "sign.refuse.no_target" );

		design = SignDesign.Read( request.Design );
		if ( design is null || !design.HasText() ) return SignResult.Refuse( "sign.refuse.empty" );
		if ( policy.MaxCharsPerLine > 0 && design.LongestLine() > policy.MaxCharsPerLine )
			return SignResult.Limit( "sign.refuse.too_long", policy.MaxCharsPerLine );
		Cap( design );
		return null;
	}

	/// <summary>
	/// Brings a design's sizes down to the policy. Oversized values are lowered rather than refused,
	/// so a preset from a freer server still places.
	/// </summary>
	public static void Cap( SignDesign design )
	{
		if ( policy.MaxFontSize > 0 )
			foreach ( var line in design.Lines ) line.Size = MathF.Min( line.Size, MathF.Max( policy.MaxFontSize, SignDesign.MinSize ) );
		if ( policy.MaxScale > 0 ) design.Scale = MathF.Min( design.Scale, MathF.Max( policy.MaxScale, SignDesign.MinScale ) );
		if ( policy.MaxViewDistance > 0 ) design.ViewDistance = MathF.Min( design.ViewDistance, MathF.Max( policy.MaxViewDistance, SignDesign.MinViewDistance ) );
		CapSize( design );
	}

	// Long lines, large text and scale multiply, so the finished screen has a limit of its own:
	// the scale comes down first, then the text sizes.
	static void CapSize( SignDesign design )
	{
		for ( var pass = 0; pass < 2; pass++ )
		{
			var size = SignLayout.Size( design );
			var factor = 1f;
			if ( policy.MaxWidth > 0 && size.x > policy.MaxWidth ) factor = policy.MaxWidth / size.x;
			if ( policy.MaxHeight > 0 && size.y > policy.MaxHeight ) factor = MathF.Min( factor, policy.MaxHeight / size.y );
			if ( factor >= 1f ) return;

			if ( pass == 0 )
				design.Scale = MathF.Max( design.Scale * factor, SignDesign.MinScale );
			else
				foreach ( var line in design.Lines ) line.Size = MathF.Max( line.Size * factor, SignDesign.MinSize );
		}
	}

	/// <summary>The body to weld to: a prop or other physics object, never the map.</summary>
	static GameObject WeldTarget( GameObject target )
	{
		if ( ToolMode.IsWorldObject( target ) ) return null;
		var body = target.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors );
		return body.IsValid() ? body.GameObject : null;
	}

	/// <summary>Creates the networked screen. Public so tests and host games can place one directly.</summary>
	public static GameObject Spawn( Connection owner, SignDesign design, Transform pose, GameObject weldTo )
	{
		var go = new GameObject( false, "sign" );
		go.Tags.Add( "removable" );
		// Aimable by tools, but never in a player's way.
		go.Tags.Add( "nocollide_props" );
		// The host's placement trace looks past screens, as a surface behind one is still the surface.
		go.Tags.Add( "sign_screen" );
		go.WorldTransform = pose;

		var screen = go.AddComponent<SignScreen>();
		screen.Design = design.Write();
		screen.ShownChars = policy.MaxShownChars;

		go.AddComponent<BoxCollider>();
		var body = go.AddComponent<Rigidbody>();
		body.MassOverride = 1f;
		body.MotionEnabled = weldTo is not null;
		screen.Fit();

		if ( weldTo is not null )
		{
			var weld = new GameObject( go, true, "weld" );
			weld.Tags.Add( "constraint" );
			var joint = weld.AddComponent<FixedJoint>();
			joint.Attachment = Joint.AttachmentMode.Auto;
			joint.Body = weldTo;
			joint.EnableCollision = false;
			joint.LinearFrequency = 0;
			joint.AngularFrequency = 0;
		}

		Ownable.Set( go, owner );
		screen.Admitted = true;
		go.Enabled = true;
		go.NetworkSpawn( true, null );
		return go;
	}

	/// <summary>
	/// A screen that came from a paste, duplicate or save. It is held to the same rules as a placed
	/// one: a design that doesn't parse, an excluded tool or a full screen limit removes it, sizes and
	/// text are cut to the policy, and a screen whose weld target didn't come along is frozen where it is.
	/// </summary>
	public static void Arrived( SignScreen screen )
	{
		if ( !screen.IsValid() || screen.Admitted ) return;

		var go = screen.GameObject;
		var owner = go.GetComponent<Ownable>()?.Owner;
		var design = SignDesign.Read( screen.Design );
		var refusal = Refusal( screen, owner, design );
		if ( refusal is not null )
		{
			Log.Info( $"sign: removed arriving screen {go.Id}: {refusal.Reason}" );
			if ( owner is not null ) SignRefuse.Send( owner, refusal.Reason, refusal.Tokens );
			go.Destroy();
			return;
		}

		var max = policy.MaxCharsPerLine;
		if ( max > 0 )
			foreach ( var line in design.Lines )
				if ( line.Text.Length > max ) line.Text = line.Text.Substring( 0, max );
		Cap( design );
		screen.Design = design.Write();
		screen.ShownChars = policy.MaxShownChars;
		if ( !float.IsFinite( screen.Number ) ) screen.Number = 0f;
		Unweld( go );
		screen.Admitted = true;
		Log.Info( $"sign: screen {go.Id} arrived by paste or save \"{Summary( design )}\"" );
	}

	// Screens still waiting to be admitted don't count, so a large paste keeps as many as fit.
	static SignResult Refusal( SignScreen screen, Connection owner, SignDesign design )
	{
		if ( !SignGameItems.Allows( "sign" ) ) return SignResult.Refuse( "sign.refuse.unavailable" );
		if ( design is null || !design.HasText() ) return SignResult.Refuse( "sign.refuse.empty" );

		var others = All().Where( other => other != screen && other.Admitted && !other.GameObject.IsDestroyed ).ToList();
		if ( policy.MaxScreensServer > 0 && others.Count >= policy.MaxScreensServer )
			return SignResult.Limit( "sign.refuse.server_total", policy.MaxScreensServer );

		var id = SignOwners.KeyOf( screen.GameObject, owner?.Id ?? Guid.Empty );
		if ( id != Guid.Empty && policy.MaxScreensPerPlayer > 0 && others.Count( other => OwnerOf( other ) == id ) >= policy.MaxScreensPerPlayer )
			return SignResult.Limit( "sign.refuse.limit", policy.MaxScreensPerPlayer );
		return null;
	}

	// A weld whose prop wasn't copied would leave a loose body: drop it and hold the screen still.
	static void Unweld( GameObject go )
	{
		var joint = go.GetComponentInChildren<FixedJoint>( true );
		if ( !joint.IsValid() || (joint.Body.IsValid() && joint.Body != go) ) return;

		joint.GameObject.Destroy();
		var body = go.GetComponent<Rigidbody>();
		if ( body.IsValid() ) body.MotionEnabled = false;
	}

	public static void Removed( SignScreen screen )
	{
		if ( screen is null || screen.Scene is null || screen.Scene.IsDestroyed ) return;
		Log.Info( $"sign: screen {screen.GameObject.Id} removed" );
	}

	/// <summary>Every screen in the active scene.</summary>
	public static List<SignScreen> All()
		=> Game.ActiveScene?.GetAllComponents<SignScreen>().ToList() ?? new List<SignScreen>();

	/// <summary>How many screens a player owns.</summary>
	public static int CountFor( Guid owner )
		=> All().Count( screen => !screen.GameObject.IsDestroyed && OwnerOf( screen ) == owner );

	static Guid OwnerOf( SignScreen screen )
		=> SignOwners.KeyOf( screen.GameObject, screen.GameObject.GetComponent<Ownable>()?.Owner?.Id ?? Guid.Empty );

	static bool Finite( Vector3 value ) => float.IsFinite( value.x ) && float.IsFinite( value.y ) && float.IsFinite( value.z );

	static string Who( Connection caller ) => $"{caller.DisplayName} [{caller.Id}]";

	// The first line with text, short, for the host log.
	static string Summary( SignDesign design )
	{
		var text = design.Lines.FirstOrDefault( line => !string.IsNullOrWhiteSpace( line.Text ) )?.Text ?? "";
		return text.Length > 48 ? text.Substring( 0, 48 ) : text;
	}
}
