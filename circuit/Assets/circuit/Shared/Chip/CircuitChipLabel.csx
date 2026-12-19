/// <summary>
/// The red error line a halted chip shows above itself, and its red tint. Made locally on every
/// machine from the chip's synced error; never saved or networked.
/// </summary>
public sealed class CircuitChipLabel
{
	GameObject holder;
	TextRenderer text;
	string shown;
	bool tinted;
	Color tint = Color.White;

	/// <summary>
	/// Shows <paramref name="error"/> above <paramref name="chip"/> (or hides the label when it is empty).
	/// </summary>
	public void Show( GameObject chip, string error )
	{
		error ??= "";
		Tint( chip, error.Length > 0 );

		if ( error.Length == 0 )
		{
			Clear();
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
