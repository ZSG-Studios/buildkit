// Requires tool08. Run() is the same-generation control. For reload coverage call
// Begin(), change only an independent witness, verify its new value, then Resume().
// No Start hook, host state, player, scene objects or history are involved.
public static class StackToolCallbackTests
{
	static readonly StackCallbackPair pair = new();

	public static string Run()
	{
		var ready = Begin();
		return ready == "READY" ? Resume() : ready;
	}

	public static string Begin()
	{
		if ( pair.First is not null || pair.Second is not null ) return "BLOCKED pending callbacks";
		var first = new StackCallbackReceiver();
		var second = new StackCallbackReceiver();
		pair.First = first;
		pair.Second = second;
		return "READY";
	}

	public static string Resume()
	{
		var first = pair.First;
		var second = pair.Second;
		var stage = "Alive";
		try
		{
			if ( first is null || second is null ) return "FAIL callback state missing";
			if ( first.Events.Placed is not null || second.Events.Placed is not null ) return "FAIL tool owns batch accounting";
			if ( !first.Events.Alive() || !second.Events.Alive() ) return "FAIL initial presence";
			first.Present = false;
			if ( first.Events.Alive() || !second.Events.Alive() ) return "FAIL presence crossed tools";
			first.Present = true;
			if ( !first.Events.Alive() ) return "FAIL stale presence";

			stage = "Spawned";
			first.Undo.Group = 31;
			second.Undo.Group = 47;
			second.Events.Spawned( null, 9 );
			first.Events.Spawned( null, 3 );
			if ( !first.SpawnMatches( 31, 3 ) || !second.SpawnMatches( 47, 9 ) ) return "FAIL Spawned receiver or undo";

			stage = "Finished";
			first.Events.Finished( first.Copies );
			second.Events.Finished( second.Copies );
			if ( !first.FinishMatches() || !second.FinishMatches() ) return "FAIL Finished receiver, list or undo";
			return "";
		}
		catch ( Exception ex )
		{
			return $"FAIL {stage} {ex.Message}";
		}
		finally
		{
			pair.First = null;
			pair.Second = null;
		}
	}
}

public sealed class StackCallbackPair
{
	public StackCallbackReceiver First;
	public StackCallbackReceiver Second;
}

public sealed class StackCallbackReceiver
{
	public readonly StackUndoTarget Undo = new();
	public readonly List<GameObject> Copies = new();
	public readonly StackJobEvents Events;
	public bool Present = true;
	int spawned;
	int finished;
	int remaining;
	StackUndoTarget spawnUndo;
	StackUndoTarget finishUndo;
	List<GameObject> received;

	public StackCallbackReceiver()
	{
		Events = new StackToolJobCallbacks( Undo, IsPresent, OnSpawned, OnFinished ).Bind();
	}

	bool IsPresent() => Present;

	void OnSpawned( GameObject copy, int left, StackUndoTarget target )
	{
		spawned++;
		remaining = left;
		spawnUndo = target;
	}

	void OnFinished( List<GameObject> copies, StackUndoTarget target )
	{
		finished++;
		received = copies;
		finishUndo = target;
	}

	public bool SpawnMatches( int group, int left ) =>
		spawned == 1 && finished == 0 && remaining == left && spawnUndo == Undo && spawnUndo.Group == group;

	public bool FinishMatches() =>
		spawned == 1 && finished == 1 && finishUndo == Undo && received == Copies;
}
