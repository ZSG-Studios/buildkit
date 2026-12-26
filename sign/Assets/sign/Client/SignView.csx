using Sandbox.UI;

/// <summary>
/// Draws one screen on this machine with world panels: one face, or two when two sided. Used by
/// placed screens and by the tool's preview. Nothing it creates is saved or networked.
/// </summary>
public sealed class SignView
{
	/// <summary>Layout pixels per world unit at scale 1 (a world panel is 20 device pixels a unit, at UI scale 2).</summary>
	public const float Pixels = 10f;

	readonly List<GameObject> faces = new();
	readonly List<Panel> bodies = new();
	readonly List<List<Label>> labels = new();
	readonly List<Panel> panels = new();
	readonly int order = SignDrawBudget.NextOrder();
	float distance;
	string built;
	bool builtTint;
	float nextText;

	/// <summary>
	/// Shows <paramref name="design"/> at <paramref name="pose"/>. <paramref name="key"/> rebuilds the
	/// panels when it changes. <paramref name="screen"/> supplies placeholder values (null for a preview)
	/// and <paramref name="tint"/> marks a preview.
	/// </summary>
	public void Draw( GameObject parent, Transform pose, SignDesign design, string key, SignScreen screen, Color? tint )
	{
		var camera = Game.ActiveScene?.Camera;
		if ( !camera.IsValid() || camera.WorldPosition.Distance( pose.Position ) > design.ViewDistance )
		{
			Close();
			return;
		}

		distance = camera.WorldPosition.Distance( pose.Position );
		// Previews always draw; placed screens share a budget, nearest first.
		if ( screen.IsValid() && !SignDrawBudget.Admit( this, distance ) )
		{
			Close();
			return;
		}

		var sides = design.TwoSided && !design.FaceViewer ? 2 : 1;
		if ( built != key || builtTint != tint.HasValue || faces.Count != sides || faces.Any( face => !face.IsValid() ) )
		{
			// Keeps the draw budget slot: only the panels are rebuilt.
			DestroyFaces();
			for ( var i = 0; i < sides; i++ ) Build( parent, design, tint );
			built = key;
			builtTint = tint.HasValue;
			nextText = 0f;
		}

		for ( var i = 0; i < faces.Count; i++ )
		{
			var turn = i == 0 ? Rotation.Identity : Rotation.FromYaw( 180f );
			var rotation = pose.Rotation * turn;
			faces[i].WorldTransform = new Transform( pose.Position + rotation.Forward * (SignLayout.HalfDepth * 0.4f), rotation, Vector3.One * design.Scale );
			if ( tint.HasValue ) bodies[i].Style.BorderColor = tint.Value.WithAlpha( 1f );
			// World panels draw from both sides, so a face seen from behind (mirrored) is not drawn.
			panels[i].Style.Opacity = design.FaceViewer || (camera.WorldPosition - pose.Position).Dot( rotation.Forward ) >= 0f ? 1f : 0f;
		}

		var animated = design.Lines.Any( line => line.Effect != SignEffect.None );
		if ( nextText <= 0f || Time.Now >= nextText || (animated && SignDrawBudget.Turn( order )) )
			Animate( design, screen );
	}

	/// <summary>How far the camera was at the last draw.</summary>
	public float Distance() => distance;

	void Build( GameObject parent, SignDesign design, Color? tint )
	{
		var surface = new GameObject( false, "sign_face" );
		surface.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		surface.NetworkMode = NetworkMode.Never;
		surface.Parent = parent;

		var world = surface.AddComponent<Sandbox.WorldPanel>();
		// Roomy, so an estimate that falls short never clips: the box inside sizes itself to the text.
		var size = SignLayout.Size( design ) / design.Scale;
		world.PanelSize = new Vector2( MathF.Min( size.x * 2f + 40f, 800f ), MathF.Min( size.y * 1.5f + 20f, 800f ) ) * (Pixels * 2f);
		world.InteractionRange = 0f;
		world.Billboard = design.FaceViewer ? TextRenderer.BillboardMode.YOnly : TextRenderer.BillboardMode.None;
		surface.Enabled = true;

		var root = world.GetPanel();
		root.Style.JustifyContent = Justify.Center;
		root.Style.AlignItems = Align.Center;

		var body = root.AddChild<Panel>();
		body.Style.FlexDirection = FlexDirection.Column;
		body.Style.AlignItems = Align.Stretch;
		body.Style.FlexShrink = 0;
		body.Style.Set( "padding", Px( design.Padding ) );
		body.Style.BorderWidth = Length.Pixels( design.Border * Pixels );
		body.Style.BorderColor = design.Border > 0f ? design.BorderColor : Color.Transparent;
		body.Style.BackgroundColor = design.Background ? design.BackgroundColor.WithAlpha( design.Opacity ) : Color.Transparent;
		if ( !design.Background ) body.Style.BorderColor = Color.Transparent;
		if ( tint.HasValue ) body.Style.Opacity = 0.7f;

		var width = SignLayout.Size( design ).x / design.Scale - (design.Padding + design.Border) * 2f;
		var list = new List<Label>();
		foreach ( var line in design.Lines )
		{
			var row = body.AddChild<Panel>();
			row.Style.FlexShrink = 0;
			row.Style.Height = Length.Pixels( line.Size * SignLayout.LineHeight * Pixels );
			row.Style.AlignItems = Align.Center;
			row.Style.JustifyContent = line.Align == SignAlign.Left ? Justify.FlexStart
				: line.Align == SignAlign.Right ? Justify.FlexEnd : Justify.Center;
			if ( line.Effect == SignEffect.Scroll )
			{
				row.Style.Width = Length.Pixels( width * Pixels );
				row.Style.Overflow = OverflowMode.Hidden;
				row.Style.JustifyContent = Justify.FlexStart;
			}

			var label = row.AddChild<Label>();
			label.Tokenize = false;
			label.Style.FlexShrink = 0;
			label.Style.WhiteSpace = WhiteSpace.Pre;
			label.Style.FontFamily = line.Font;
			label.Style.FontSize = Length.Pixels( line.Size * Pixels );
			label.Style.FontWeight = line.Bold ? 800 : 400;
			label.Style.FontColor = line.Color;
			if ( line.Italic ) label.Style.Set( "font-style", "italic" );
			if ( line.Outline )
			{
				label.Style.TextStrokeWidth = Length.Pixels( MathF.Max( line.Size * Pixels * 0.08f, 1f ) );
				label.Style.TextStrokeColor = line.OutlineColor;
			}
			if ( line.Shadow )
			{
				var offset = MathF.Max( line.Size * Pixels * 0.07f, 1f ).ToString( "0.#", System.Globalization.CultureInfo.InvariantCulture );
				label.Style.Set( "text-shadow", $"{offset}px {offset}px 2px rgba( 0, 0, 0, 0.85 )" );
			}
			list.Add( label );
		}

		faces.Add( surface );
		bodies.Add( body );
		labels.Add( list );
		panels.Add( root );
	}

	static string Px( float units ) => (units * Pixels).ToString( "0.#", System.Globalization.CultureInfo.InvariantCulture ) + "px";

	void Animate( SignDesign design, SignScreen screen )
	{
		var refresh = Time.Now >= nextText;
		SignContext context = null;
		if ( refresh )
		{
			nextText = Time.Now + 0.25f;
			context = Context( screen );
		}

		var width = SignLayout.Size( design ).x / design.Scale - (design.Padding + design.Border) * 2f;
		foreach ( var face in labels )
		{
			for ( var i = 0; i < face.Count && i < design.Lines.Count; i++ )
			{
				var line = design.Lines[i];
				var label = face[i];
				if ( refresh ) label.Text = SignText.Cut( SignText.Resolve( line.Text, context ), screen.IsValid() ? screen.ShownChars : 0 );

				if ( line.Effect == SignEffect.Rainbow )
					label.Style.FontColor = new ColorHsv( (Time.Now * 90f + i * 45f) % 360f, 0.85f, 1f ).ToColor().WithAlpha( line.Color.a );
				else if ( line.Effect == SignEffect.Pulse )
					label.Style.Opacity = 0.3f + 0.7f * MathF.Abs( MathF.Sin( Time.Now * 2.5f ) );
				else if ( line.Effect == SignEffect.Scroll )
				{
					var text = label.Text?.Length ?? 0;
					var length = text * line.Size * SignLayout.GlyphWidth;
					var travel = width + length;
					var rate = screen.IsValid() ? screen.ScrollRate : 1f;
					var x = travel <= 0f ? 0f : width - ((Time.Now * line.Size * 2f * rate) % travel + travel) % travel;
					label.Style.Set( "transform", $"translateX( {Px( x )} )" );
				}
			}
		}
	}

	static SignContext Context( SignScreen screen )
	{
		var owner = screen.IsValid() ? screen.GameObject.GetComponent<Ownable>()?.Owner : Connection.Local;
		return new SignContext
		{
			Players = Connection.All.Count,
			MaxPlayers = Networking.MaxPlayers,
			ClockSeconds = screen.IsValid() ? screen.ClockSeconds : (int)DateTime.Now.TimeOfDay.TotalSeconds,
			Owner = owner?.DisplayName ?? "",
			Server = Networking.ServerName ?? "",
			Map = Networking.MapName ?? "",
			Number = screen.IsValid() ? screen.ShownNumber() : 0f
		};
	}

	/// <summary>Removes the panels and gives up the draw budget slot.</summary>
	public void Close()
	{
		DestroyFaces();
		SignDrawBudget.Release( this );
	}

	void DestroyFaces()
	{
		foreach ( var face in faces )
			if ( face.IsValid() ) face.Destroy();
		faces.Clear();
		bodies.Clear();
		labels.Clear();
		panels.Clear();
		built = null;
	}
}
