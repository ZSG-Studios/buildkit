using System.Collections.Generic;
using Sandbox;

namespace Buildkit.Extender;

// Told after Sandbox did the thing, for Events.On. They report and cannot undo; refuse beforehand with Rules.

/// <summary>Host only: something was spawned.</summary>
public sealed class SpawnedEvent : ExtenderEvent
{
	internal SpawnedEvent( Connection player, ISpawner spawner, IReadOnlyList<GameObject> objects )
	{
		Player = player;
		Spawner = spawner;
		Objects = objects;
	}

	public Connection Player { get; }
	public ISpawner Spawner { get; }
	public IReadOnlyList<GameObject> Objects { get; }
}

/// <summary>Host only: a tool did something.</summary>
public sealed class ToolUsedEvent : ExtenderEvent
{
	internal ToolUsedEvent( Connection player, ToolMode tool, IReadOnlyList<GameObject> created )
	{
		Player = player;
		Tool = tool;
		Created = created;
	}

	public Connection Player { get; }
	public ToolMode Tool { get; }
	public IReadOnlyList<GameObject> Created { get; }
}

/// <summary>Host only: a player joined.</summary>
public sealed class PlayerJoinedEvent : ExtenderEvent
{
	internal PlayerJoinedEvent( PlayerData player ) => Player = player;
	public PlayerData Player { get; }
}

/// <summary>Host only: a player undid something.</summary>
public sealed class UndoneEvent : ExtenderEvent
{
	internal UndoneEvent( Connection player, string name )
	{
		Player = player;
		Name = name;
	}

	public Connection Player { get; }
	public string Name { get; }
}

/// <summary>Every machine: the host cleaned up the map.</summary>
public sealed class CleanedUpEvent : ExtenderEvent
{
	internal CleanedUpEvent( int removed, int restored )
	{
		Removed = removed;
		Restored = restored;
	}

	public int Removed { get; }
	public int Restored { get; }
}

/// <summary>Host only: a player changed an object's material or whether it breaks, in the inspector.</summary>
public sealed class InspectorChangedEvent : ExtenderEvent
{
	internal InspectorChangedEvent( Connection player, GameObject target, string kind, string before, string after )
	{
		Player = player;
		Target = target;
		Kind = kind;
		Before = before;
		After = after;
	}

	public Connection Player { get; }
	public GameObject Target { get; }

	/// <summary>"material" or "breakable".</summary>
	public string Kind { get; }

	/// <summary>A material path or group name, "original", "breakable" or "unbreakable".</summary>
	public string Before { get; }
	public string After { get; }
}
