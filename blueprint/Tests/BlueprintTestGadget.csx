/// <summary>
/// Test-only component with [Property] data of several kinds, including a reference to another
/// object, so the round trip can check every value survives a copy and paste.
/// </summary>
public sealed class BlueprintTestGadget : Component
{
	[Property] public float Power { get; set; }

	[Property] public string Label { get; set; }

	[Property] public Color Tint { get; set; }

	[Property] public bool Armed { get; set; }

	[Property] public GameObject Target { get; set; }
}
