/// <summary>
/// The red error line a halted chip shows above itself, and its red tint. Made locally on every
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

		if ( error.Length == 0 || !Near( chip ) )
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
			text.TextScope = new TextRendering.Scope( error.Length > 80 ? error.Substring( 0, 80 ) + "…" : error, CircuitLook.Invalid, 24 );
		}

		holder.WorldTransform = new Transform( chip.WorldPosition + Vector3.Up * 12, Rotation.Identity, 0.25f );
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
	bool Near( GameObject chip )
	{
		var camera = Game.ActiveScene?.Camera;
		if ( camera is null ) return false;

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
