/// <summary>
/// Test-only component with [Property] data of several kinds, including references to another object
/// and to a component, a list of wire-like entries that each hold a component reference (the way
/// Circuit stores wires) and a long multi-line source text (the way a Chip stores its code), so the
/// round trip can check every value survives a copy and paste.
/// </summary>
public sealed class BlueprintTestGadget : Component
{
	[Property] public float Power { get; set; }

	[Property] public string Label { get; set; }

	[Property] public Color Tint { get; set; }

	[Property] public bool Armed { get; set; }

	[Property] public GameObject Target { get; set; }

	[Property] public Component Source { get; set; }

	[Property] public List<BlueprintTestWire> Wires { get; set; } = new();

	[Property] public string Code { get; set; }
}

/// <summary>
/// Test-only wire entry: a nested class holding a component reference, like Circuit's wires.
/// </summary>
public sealed class BlueprintTestWire
{
	[Property] public string Input { get; set; }

	[Property] public Component Source { get; set; }

	[Property] public GameObject Link { get; set; }
}

/// <summary>
/// Test-only spawn listener that refuses every spawn, as a host game's limit would.
/// </summary>
public sealed class BlueprintTestSpawnBlocker : Component, Global.ISpawnEvents
{
	public int Refused { get; set; }

	public void OnSpawn( Global.ISpawnEvents.SpawnData e )
	{
		Refused++;
		e.Cancelled = true;
	}
}

/// <summary>
/// Test-only tool action listener that remembers what the last finished tool action created.
/// </summary>
public sealed class BlueprintTestToolListener : Component, IToolActionEvents
{
	public List<GameObject> Created { get; set; }

	public int Posted { get; set; }

	public void OnPostToolAction( IToolActionEvents.PostActionData e )
	{
		Posted++;
		Created = e.CreatedObjects;
	}
}

/// <summary>
/// Test-only undo listener that remembers every undo that ran: how many, and the last one's name
/// and how many objects it removed.
/// </summary>
public sealed class BlueprintTestUndoListener : Component, Global.IUndoEvents
{
	public int Undone { get; set; }

	public string LastName { get; set; }

	public int LastCount { get; set; }

	public void OnUndone( UndoEvent e )
	{
		Undone++;
		LastName = e.Name;
		LastCount = e.Objects?.Count ?? 0;
	}
}
