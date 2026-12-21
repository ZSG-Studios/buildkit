/// <summary>
/// The red error label a halted chip shows above itself, and its red tint. Made locally on every
/// machine from the chip's synced error; never saved or networked. The label is made only when the
/// machine has a view and the chip is near its camera, and hidden (not destroyed) while the chip
/// isn't, with a margin so a chip at the edge of draw distance doesn't flicker: it shows within
/// 90% of <see cref="CircuitView.DrawDistance"/> and hides past it.
/// </summary>
public sealed class CircuitChipLabel
{
	GameObject holder;
	TextRenderer text;
	string shown;
	bool tinted;
	bool visible = true;
	Color tint = Color.White;

	/// <summary>
	/// Shows <paramref name="error"/> above <paramref name="chip"/> (or hides the label when it is
	/// empty). Nothing is created while the chip is out of view or on a dedicated server; the
	/// label is hidden, not destroyed, while it isn't near.
	/// </summary>
	public void Show( GameObject chip, string error )
	{
		error ??= "";
		Tint( chip, error.Length > 0 );

		var camera = error.Length == 0 ? null : Game.ActiveScene?.Camera;
		if ( !camera.IsValid() || !Near( chip, camera ) )
		{
			if ( holder.IsValid() ) holder.Enabled = false;
			return;
		}

		if ( !text.IsValid() )
		{
			holder = new GameObject( chip, true, "circuit_chip_label" );
			holder.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
			text = holder.AddComponent<TextRenderer>();
			text.Billboard = TextRenderer.BillboardMode.Always;
			shown = null;
		}

		if ( !holder.Enabled ) holder.Enabled = true;

		if ( shown != error )
		{
			shown = error;
			text.TextScope = new TextRendering.Scope( Wrap( error ), CircuitLook.Invalid, 24 )
			{
				Outline = new TextRendering.Outline { Enabled = true, Size = 1.5f, Color = Color.Black }
			};
		}

		// Lift in the billboard's plane so looking down at the chip also clears its face.
		// Bound the apparent size nearby and the world footprint at a distance.
		var distance = Math.Min( 128f, camera.WorldPosition.Distance( chip.WorldPosition ) );
		var lift = Math.Min( 0.32f * distance, 10f + 0.175f * distance );
		holder.WorldTransform = new Transform( chip.WorldPosition + camera.WorldRotation.Up * lift,
			Rotation.Identity, Math.Max( 0.001f, distance * 0.00155f ) );
	}

	/// <summary>
	/// Retains the existing 80-character preview. Wrap words and split oversized tokens.
	/// </summary>
	public static string Wrap( string error )
	{
		const int width = 27;
		if ( error.Length > 80 )
			error = error.Substring( 0, char.IsHighSurrogate( error[79] ) ? 79 : 80 ) + "…";
		error = error.Replace( "\r", " " ).Replace( "\n", " " ).Replace( "\t", " " ).Trim();
		var result = "";
		while ( error.Length > width )
		{
			var end = width;
			while ( end > 0 && error[end] != ' ' ) end--;
			if ( end == 0 ) end = char.IsHighSurrogate( error[width - 1] ) ? width - 1 : width;
			result += error.Substring( 0, end ) + "\n";
			error = error.Substring( end ).TrimStart();
		}
		return result + error;
	}

	/// <summary>
	/// Removes the label (the tint stays as it is).
	/// </summary>
	public void Clear()
	{
		if ( holder.IsValid() ) holder.Destroy();
		holder = null;
		text = null;
		shown = null;
		visible = true;
	}

	// Whether the label should be on now: near the camera, with a margin at the edge (a chip shown
	// at the 90% ring stays shown until the full draw distance, and one hidden there comes back at
	// 90%), so crossing the boundary doesn't flicker. No camera (a dedicated server, or a cameraless
	// editor view) means no label.
	bool Near( GameObject chip, CameraComponent camera )
	{
		var distance = camera.WorldPosition.DistanceSquared( chip.WorldPosition );
		var limit = CircuitView.DrawDistance * (visible ? 1f : 0.9f);
		visible = distance <= limit * limit;
		return visible;
	}

	void Tint( GameObject chip, bool red )
	{
		if ( red == tinted || !chip.IsValid() ) return;

		var renderer = chip.GetComponent<ModelRenderer>();
		if ( !renderer.IsValid() ) return;

		if ( red ) tint = renderer.Tint;
		renderer.Tint = red ? CircuitLook.Invalid : tint;
		tinted = red;
	}
}
