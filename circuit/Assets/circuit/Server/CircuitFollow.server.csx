//
// Host only. Inputs that hold where an object is, kept up to date without asking objects that stand still.
//

/// <summary>An object whose place some input holds. The engine calls <see cref="Hook"/> when it moves.</summary>
public sealed class CircuitFollowObject
{
	public GameObject Object;
	public readonly List<CircuitFollowTarget> Targets = new();
	public Action Hook;

	/// <summary>Where it was when it was last armed. An object that is elsewhere without having reported it, as an
	/// animated bone, one moved by a transform proxy or one whose hook a script reload killed, is found by this.</summary>
	public Vector3 Place;
	public Rotation Turn;

	/// <summary>Listening for the next move. Off from a move until its parts were visited, so a moving object
	/// costs one call per visit, however often it moves.</summary>
	public bool Armed;

	/// <summary>How many of <see cref="Targets"/> this pass has queued.</summary>
	public int Next;

	/// <summary>Its place in <see cref="CircuitFollowState.Watched"/>.</summary>
	public int Index;

	/// <summary>It was removed and its parts are queued.</summary>
	public bool Gone;

	public void Arm()
	{
		if ( Armed || !Object.IsValid() ) return;
		Armed = true;
		Place = Object.WorldPosition;
		Turn = Object.WorldRotation;
		// A new one each time: a script reload can leave an old one that calls nothing.
		Hook = Report;
		Object.Transform.OnTransformChanged += Hook;
	}

	void Report() => CircuitFollow.Moved( this );

	public bool Elsewhere() => Object.WorldPosition != Place || Object.WorldRotation != Turn;

	public void Disarm()
	{
		if ( !Armed ) return;
		Armed = false;
		if ( Object.IsValid() ) Object.Transform.OnTransformChanged -= Hook;
	}
}

/// <summary>A part with an input that follows something.</summary>
public sealed class CircuitFollowTarget
{
	public CircuitComponent Part;
	public readonly List<CircuitFollowObject> Objects = new();

	/// <summary>Its wires at the last visit: another number means it has to be visited again.</summary>
	public int Wires;
	public bool Queued;
	public bool Dropped;
}

/// <summary>What <see cref="CircuitFollow"/> keeps between ticks.</summary>
public sealed class CircuitFollowState
{
	public readonly Dictionary<CircuitComponent, CircuitFollowTarget> Targets = new();
	public readonly Dictionary<GameObject, CircuitFollowObject> Objects = new();

	/// <summary>The same objects as a list, walked every tick to find removed ones.</summary>
	public readonly List<CircuitFollowObject> Watched = new();
	public int WatchCursor;

	/// <summary>A removed object's parts wait: the next pass starts without waiting for the interval.</summary>
	public bool Urgent;

	/// <summary>Parts to look at in every pass: no event tells when a player steps out of sight, or which of
	/// several objects became the nearest.</summary>
	public readonly CircuitComponentRing Polled = new();

	/// <summary>What moved, and which parts got a new object, since this pass began: the next pass takes them.</summary>
	public List<CircuitFollowObject> Moved = new();
	public List<CircuitFollowTarget> Due = new();

	/// <summary>The pass going on now.</summary>
	public List<CircuitFollowObject> PassObjects = new();
	public List<CircuitFollowTarget> PassTargets = new();
	public int ObjectNext;
	public int TargetNext;
	public int PollLeft;
	public int CheckLeft;
	public bool Running;

	public int PollCursor;
	public int CheckCursor;

	/// <summary>Simulated seconds since the last pass began.</summary>
	public double Clock;

	/// <summary>Visits made since the scripts loaded, for tests.</summary>
	public long Visits;

	/// <summary>The objects found by the visit going on now.</summary>
	public readonly List<GameObject> Found = new();
}

/// <summary>
/// Follows objects wired into a position or an angle. One pass starts at most every <see cref="Interval"/> and
/// visits each part whose object moved once, then the few that have to be asked. A pass that doesn't fit its share
/// of the gate lane goes on next tick and the next one starts only after it, so every part gets its turn.
/// </summary>
public static class CircuitFollow
{
	/// <summary>The shortest time between two looks at where a wired object is: 20 times a second.</summary>
	public const double Interval = 0.05;

	/// <summary>How many parts a pass checks for an object or a wire that went away, or a move nobody reported.</summary>
	const int ChecksPerPass = 64;

	/// <summary>How many objects a tick checks for having been removed. That is all of them on nearly any server.</summary>
	const int GoneChecksPerTick = 1024;

	/// <summary>How many parts of one moved object are queued between two looks at the time.</summary>
	const int QueuedPerItem = 32;

	static readonly CircuitFollowState state = new();

	public static CircuitFollowState State() => state;

	/// <summary><paramref name="part"/> got a value that moves: follow it from the next pass on.</summary>
	public static void Track( CircuitComponent part )
	{
		CircuitSystem.State().Moving.Add( part );
		if ( !state.Targets.TryGetValue( part, out var target ) )
			state.Targets[part] = target = new CircuitFollowTarget { Part = part };
		Queue( target, state.Due );
	}

	public static void Forget( CircuitComponent part )
	{
		CircuitSystem.State().Moving.Remove( part );
		state.Polled.Remove( part );
		if ( !state.Targets.TryGetValue( part, out var target ) ) return;
		state.Targets.Remove( part );
		target.Dropped = true;
		for ( var i = target.Objects.Count - 1; i >= 0; i-- ) Release( target, target.Objects[i] );
	}

	static void Queue( CircuitFollowTarget target, List<CircuitFollowTarget> into )
	{
		if ( target.Queued ) return;
		target.Queued = true;
		into.Add( target );
	}

	/// <summary>Goes on with the pass, or starts the next, for at most <paramref name="shareMs"/> of the gate lane
	/// (0: no limit). One item always goes, so a full lane slows a pass but never stops it.</summary>
	public static void Step( float delta, CircuitTickBudget gates, double shareMs )
	{
		state.Clock = Math.Min( state.Clock + delta, 1 );
		if ( state.Targets.Count == 0 && !state.Running ) return;

		// A removed object's last place must not stay behind, so its parts don't wait for the interval.
		var look = gates.Mark();
		FindGone();
		gates.Charge( look );
		if ( !state.Running )
		{
			if ( !state.Urgent && state.Clock + 0.000001 < Interval ) return;
			Begin();
		}

		var spent = 0.0;
		do
		{
			var mark = gates.Mark();
			if ( !Item() )
			{
				state.Running = false;
				return;
			}
			var before = gates.Spent;
			gates.Charge( mark );
			spent += gates.Spent - before;
		}
		while ( shareMs <= 0 || spent < shareMs );
	}

	// The parts of objects removed since the last look go into the next pass.
	static void FindGone()
	{
		var watched = state.Watched;
		for ( var i = Math.Min( GoneChecksPerTick, watched.Count ); i > 0; i-- )
		{
			state.WatchCursor = (state.WatchCursor + 1) % watched.Count;
			var item = watched[state.WatchCursor];
			if ( item.Gone || item.Object.IsValid() ) continue;
			item.Gone = true;
			state.Urgent = true;
			for ( var j = 0; j < item.Targets.Count; j++ ) Queue( item.Targets[j], state.Due );
		}
	}

	static void Begin()
	{
		state.Clock = 0;
		state.Urgent = false;
		state.Running = true;
		var objects = state.PassObjects;
		state.PassObjects = state.Moved;
		state.Moved = objects;
		var targets = state.PassTargets;
		state.PassTargets = state.Due;
		state.Due = targets;
		state.ObjectNext = 0;
		state.TargetNext = 0;
		state.PollLeft = state.Polled.Count;
		// From another place each time, so a tight physics budget is shared out.
		state.PollCursor++;
		state.CheckLeft = Math.Min( ChecksPerPass, CircuitSystem.State().Moving.Count );
	}

	// The next piece of the pass. False when it is done.
	static bool Item()
	{
		if ( state.ObjectNext < state.PassObjects.Count )
		{
			var moved = state.PassObjects[state.ObjectNext];
			for ( var i = 0; i < QueuedPerItem && moved.Next < moved.Targets.Count; i++ )
				Queue( moved.Targets[moved.Next++], state.PassTargets );
			if ( moved.Next < moved.Targets.Count ) return true;
			// Listening again before its parts read the place, so a move after that is never missed.
			moved.Next = 0;
			if ( moved.Targets.Count > 0 ) moved.Arm();
			state.ObjectNext++;
			return true;
		}

		if ( state.TargetNext < state.PassTargets.Count )
		{
			var target = state.PassTargets[state.TargetNext++];
			target.Queued = false;
			if ( !target.Dropped ) Visit( target );
			return true;
		}

		if ( state.PollLeft > 0 && state.Polled.Count > 0 )
		{
			state.PollLeft--;
			state.PollCursor = (state.PollCursor + 1) % state.Polled.Count;
			if ( state.Targets.TryGetValue( state.Polled.At( state.PollCursor ), out var polled ) ) Visit( polled );
			return true;
		}

		var ring = CircuitSystem.State().Moving;
		if ( state.CheckLeft > 0 && ring.Count > 0 )
		{
			// A handful at a time: one check is far cheaper than reading the clock around it.
			for ( var i = 0; i < 8 && state.CheckLeft > 0 && ring.Count > 0; i++ )
			{
				state.CheckLeft--;
				state.CheckCursor = (state.CheckCursor + 1) % ring.Count;
				var part = ring.At( state.CheckCursor );
				if ( !state.Targets.TryGetValue( part, out var target ) ) Track( part );
				else if ( Outdated( target ) ) Visit( target );
			}
			return true;
		}

		state.PassObjects.Clear();
		state.PassTargets.Clear();
		return false;
	}

	// A removed object doesn't move, a removed wire tells nobody, and a few kinds of move are not reported.
	static bool Outdated( CircuitFollowTarget target )
	{
		if ( !target.Part.IsValid() || target.Part.Wires.Count != target.Wires ) return true;
		for ( var i = 0; i < target.Objects.Count; i++ )
		{
			var item = target.Objects[i];
			if ( !item.Object.IsValid() || item.Object.IsDestroyed ) return true;
			// Reported here instead, so that every part of this object is visited in the next pass.
			if ( item.Elsewhere() ) Moved( item );
		}
		return false;
	}

	static void Visit( CircuitFollowTarget target )
	{
		state.Visits++;
		var part = target.Part;
		if ( !part.IsValid() || CircuitSystem.Entry( part ) is null )
		{
			Forget( part );
			return;
		}

		var found = state.Found;
		found.Clear();
		var ask = false;
		var changed = false;
		target.Wires = part.Wires.Count;
		// No foreach: each one allocates in a script.
		for ( var i = 0; i < part.Wires.Count; i++ )
		{
			var wire = part.Wires[i];
			if ( wire is null || !wire.IsLive || wire.Source is not CircuitComponent source ) continue;
			var port = part.Ports.FindInput( wire.Input );
			if ( port is null || port.Any ) continue;
			var place = port.Type == CircuitType.Vector || port.Type == CircuitType.Angle;
			if ( wire.Combine != CircuitCombine.Single )
			{
				// Once per input, at its first wire.
				if ( !place && wire.Combine != CircuitCombine.Nearest || part.WireInto( wire.Input ) != wire ) continue;
				ask |= CircuitAggregate.Moves( part, wire.Input, wire.Combine );
				changed |= CircuitAggregate.Apply( part, wire.Input, wire.Combine );
				continue;
			}
			if ( !place ) continue;

			var value = source.Output( wire.Output );
			if ( CircuitSight.Moves( value, port.Type ) )
			{
				var subject = value.First().Entity;
				if ( CircuitSight.IsPlayer( subject ) ) ask = true;
				else if ( !found.Contains( subject ) ) found.Add( subject );
			}
			// Delivered even when the object is gone, so its last place doesn't stay behind.
			changed |= part.Accept( wire.Input, value, source );
		}

		if ( changed ) CircuitSystem.MarkDirty( part );
		if ( !ask && found.Count == 0 )
		{
			Forget( part );
			return;
		}

		if ( ask ) state.Polled.Add( part );
		else state.Polled.Remove( part );
		Listen( target, found );
	}

	static void Listen( CircuitFollowTarget target, List<GameObject> found )
	{
		for ( var i = target.Objects.Count - 1; i >= 0; i-- )
			if ( !found.Contains( target.Objects[i].Object ) ) Release( target, target.Objects[i] );
		if ( target.Objects.Count == found.Count ) return;

		foreach ( var go in found )
		{
			if ( !state.Objects.TryGetValue( go, out var item ) )
			{
				item = new CircuitFollowObject { Object = go };
				state.Objects[go] = item;
				item.Index = state.Watched.Count;
				state.Watched.Add( item );
				item.Arm();
			}
			if ( target.Objects.Contains( item ) ) continue;
			target.Objects.Add( item );
			item.Targets.Add( target );
		}
	}

	/// <summary>The object moved: the next pass visits its parts. Heard once, until that pass listens again.</summary>
	public static void Moved( CircuitFollowObject item )
	{
		if ( !item.Armed ) return;
		item.Disarm();
		state.Moved.Add( item );
	}

	static void Release( CircuitFollowTarget target, CircuitFollowObject item )
	{
		target.Objects.Remove( item );
		var at = item.Targets.IndexOf( target );
		if ( at >= 0 ) item.Targets.RemoveAt( at );
		// This pass goes on with the same part.
		if ( at >= 0 && at < item.Next ) item.Next--;
		if ( item.Targets.Count > 0 ) return;
		item.Disarm();
		state.Objects.Remove( item.Object );
		// The last one takes its place in the list.
		var last = state.Watched[state.Watched.Count - 1];
		state.Watched[item.Index] = last;
		last.Index = item.Index;
		state.Watched.RemoveAt( state.Watched.Count - 1 );
	}
}
