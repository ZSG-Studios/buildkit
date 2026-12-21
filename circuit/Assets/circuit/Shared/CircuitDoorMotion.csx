/// <summary>Local hinge state. The root's actual transform is saved with the prop.
/// Inverting the signed turn about its current edge also works after duplication.</summary>
public sealed class CircuitDoorMotion : Component
{
	[Property, Hide, Sync( SyncFlags.FromHost )]
	public int Turn { get; set; }

	[Property, Hide, Sync( SyncFlags.FromHost )]
	public bool Secured { get; set; }
}
