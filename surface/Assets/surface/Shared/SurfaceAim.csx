/// <summary>
/// The local preview: the aimed prop wears the panel's settings on this machine only.
/// </summary>
public sealed class SurfaceAim
{
	// For a prop with no SurfaceState of its own.
	readonly SurfaceApplier applier = new();
	GameObject target;

	public GameObject Target => target;

	public void Show( GameObject root, int slot, SurfaceSettings settings )
	{
		if ( root != target ) Clear();
		target = root;

		var state = root.GetComponent<SurfaceState>();
		var document = SurfaceDocument.Read( state.IsValid() ? state.Look : "" );
		document.Set( slot, settings.Clamp( new SurfaceRanges() ) );
		var text = document.Write();

		if ( state.IsValid() )
		{
			applier.Restore();
			state.Preview = text;
			state.Refresh();
		}
		else applier.Show( root, text );
	}

	public void Clear()
	{
		applier.Restore();
		if ( target.IsValid() )
		{
			var state = target.GetComponent<SurfaceState>();
			if ( state.IsValid() )
			{
				state.Preview = null;
				state.Refresh();
			}
		}
		target = null;
	}
}
