/// <summary>Only a Sandbox undo may detach the property. Destroying the marker alone does nothing.</summary>
public sealed class CircuitDoorUndoToken : Component
{
	// Sandbox may already have requested deferred destruction by the time OnUndone runs.
	// Match the exact object instead of looking up components on a retiring hierarchy.
	static readonly Dictionary<GameObject, CircuitDoorUndoToken> pending = new();
	static readonly CircuitDoorUndoCompletion completion = new();
	public CircuitFadingDoor Door { get; set; }
	public Guid OwnerId { get; set; }

	protected override void OnEnabled()
	{
		base.OnEnabled();
		pending[GameObject] = this;
	}

	protected override void OnDestroy()
	{
		pending.Remove( GameObject );
		base.OnDestroy();
	}

	public static void Undone( UndoEvent e )
	{
		var objects = e?.Objects;
		if ( objects is null || pending.Count == 0 ) return;
		for ( var i = 0; i < objects.Count; i++ )
		{
			var go = objects[i];
			if ( go is null || !pending.TryGetValue( go, out var token ) ) continue;
			pending.Remove( go );
			if ( token.IsValid() ) token.Undo();
		}
	}

	void Undo()
	{
		var door = Door;
		Door = null;
		if ( !door.IsValid() || door.Owner is null || door.Owner.Id != OwnerId ) return;
		var root = door.GameObject;
		if ( !root.IsValid() || root.IsDestroyed ||
			root.Components.Get<CircuitFadingDoor>( FindMode.EverythingInSelf ) != door ) return;
		door.RequestUndo( OwnerId, completion.Finish );
	}
}

/// <summary>Recheck the exact attachment after the guarded close, even if it took several ticks.</summary>
public sealed class CircuitDoorUndoCompletion
{
	public void Finish( CircuitFadingDoor door, Guid ownerId )
	{
		if ( !Networking.IsHost || !door.IsValid() || door.IsOpen || door.Owner is null || door.Owner.Id != ownerId ) return;
		var root = door.GameObject;
		if ( !root.IsValid() || root.IsDestroyed ||
			root.Components.Get<CircuitFadingDoor>( FindMode.EverythingInSelf ) != door ) return;
		if ( CircuitNativeReset.Preflight( door, Connection.Find( ownerId ) ) is not null ) return;
		CircuitDoorAttach.Detach( door );
	}
}

/// <summary>Host-only change to a normal prop. Never hand the existing object to Sandbox undo.</summary>
public static class CircuitDoorAttach
{
	public static CircuitHostResult Attach( CircuitSpawnRequest request )
	{
		if ( !Networking.IsHost || request?.Caller is null ) return CircuitHostResult.Refuse( "circuit.refuse.unavailable" );
		if ( CircuitCatalog.IsExcluded( "control.fading_door" ) ) return CircuitHostResult.Refuse( "circuit.refuse.unknown_component" );
		if ( request.Label is not null && request.Label.Length > 256 ) return CircuitHostResult.Refuse( "circuit.refuse.door_fit" );
		var root = CircuitDoorTarget.Find( request.WeldTo, request.Caller );
		if ( !root.IsValid() ) return CircuitHostResult.Refuse( "circuit.refuse.no_target" );

		if ( !CircuitToolSelect.Allows( request.Caller, root ) || !CircuitBuildGuard.Allows( request.Caller, request.WeldTo, false ) ||
			(root != request.WeldTo && !CircuitBuildGuard.Allows( request.Caller, root, false )) )
			return CircuitHostResult.Refuse( "circuit.refuse.not_yours" );

		var door = root.AddComponent<CircuitFadingDoor>( false );
		GameObject marker = null;
		try
		{
			door.CatalogId = "control.fading_door";
			door.WireLabel = request.Label;
			door.Enabled = true;
			if ( !CircuitSystem.State().Live.Contains( door ) )
			{
				Detach( door );
				return CircuitHostResult.Refuse( "circuit.refuse.component_limit" );
			}

			var parent = CircuitSystem.State().UndoTokens.Root( root.Scene );
			marker = new GameObject( parent, false, "circuit_door_undo" );
			marker.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved | GameObjectFlags.Hidden;
			marker.NetworkMode = NetworkMode.Never;
			var token = marker.AddComponent<CircuitDoorUndoToken>();
			token.Door = door;
			token.OwnerId = request.Caller.Id;
			marker.Enabled = true;
			if ( root.Network.Active ) root.Network.Refresh( door );
			return CircuitHostResult.Done( marker );
		}
		catch
		{
			if ( marker.IsValid() ) marker.Destroy();
			if ( door.IsValid() ) Detach( door );
			throw;
		}
	}

	public static void Detach( CircuitFadingDoor door )
	{
		var root = door.GameObject;
		// OnDisabled restores the prop and unregisters this component before the snapshot.
		door.Enabled = false;
		door.Destroy();
		if ( root.IsValid() && !root.IsDestroyed && root.Network.Active ) root.Network.Refresh();
	}

}
