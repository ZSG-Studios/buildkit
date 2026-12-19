//
// Host only. Converts legacy link-pair wires to data wires, a few a step.
//

/// <summary>
/// Migrates a component's legacy wires (format 0, each riding its own ManualLink pair and beam)
/// to data wires (format 1, no object per wire), a few a step in the migration lane, skipped on
/// catch-up steps. A component migrates only once its root has been attached
/// <see cref="CircuitPolicySettings.MigrateAfterSeconds"/> and has shown an unchanged child and
/// joint count across two sweep visits (<see cref="CircuitGrouping.StableVisits"/>), so a paste or
/// a moving build isn't picked apart while it settles.
/// <para>
/// Per wire: an invalid link is pruned; otherwise the wire becomes format 1 and its old pair is
/// either kept (it carries a real stock Sandbox wire — untagged, unstamped, and
/// <see cref="CircuitGrouping"/> treats it as grouping), destroyed (the roots are joint-grouped, or
/// a pair joins them already), or adopted (destroy its beam, tag and stamp it as the roots' group
/// pair). Then the wire's <c>Link</c> is cleared and the component recounted. Migration is one-way:
/// a build migrated by this build has no per-wire objects for older Circuit builds to read.
/// </para>
/// </summary>
public static class CircuitWireMigration
{
	/// <summary>
	/// Runs one step of migration over the live components from
	/// <see cref="CircuitSystemState.MigrationCursor"/>, at most
	/// <see cref="CircuitPolicySettings.MigrationsPerTick"/> wires, within
	/// <see cref="CircuitPolicySettings.MigrationMsPerTick"/> (the lane's first wire always runs).
	/// Skipped entirely on catch-up steps (the engine running a second step in one frame).
	/// </summary>
	public static void Step( bool catchUp )
	{
		var policy = CircuitPolicy.Current();
		if ( !policy.MigrateLegacyWires ) return;

		var state = State();
		state.Migration.Begin( policy.MigrationMsPerTick, catchUp );
		if ( catchUp ) return;

		var order = state.Order;
		var total = order.Count;
		if ( total == 0 ) return;

		var budget = state.Migration;
		var migrated = 0;
		var visits = Math.Min( total, Math.Max( policy.MigrationsPerTick * 4, 64 ) );
		for ( var i = 0; i < visits && migrated < policy.MigrationsPerTick; i++ )
		{
			var component = order.At( (state.MigrationCursor + i) % total );
			if ( !component.IsValid() || !state.Entries.TryGetValue( component, out var entry ) ) continue;
			if ( entry.AttachedAge < policy.MigrateAfterSeconds || CircuitGrouping.StableVisits( component ) < 2 ) continue;
			if ( !HasLegacyWires( component ) ) continue;

			migrated += Migrate( component, budget, policy.MigrationsPerTick - migrated );
		}

		state.MigrationCursor = (state.MigrationCursor + visits) % total;
	}

	/// <summary>
	/// Whether <paramref name="component"/> still has wires in the legacy format.
	/// </summary>
	public static bool HasLegacyWires( CircuitComponent component )
	{
		foreach ( var wire in component.Wires )
		{
			if ( wire is not null && wire.Format < 1 ) return true;
		}

		return false;
	}

	/// <summary>
	/// Migrates up to <paramref name="max"/> of <paramref name="component"/>'s legacy wires,
	/// within <paramref name="budget"/> (the window's first wire always runs). Returns how many
	/// wires went (migrated or pruned).
	/// </summary>
	public static int Migrate( CircuitComponent component, CircuitTickBudget budget, int max )
	{
		var done = 0;
		var changed = false;

		for ( var i = component.Wires.Count - 1; i >= 0 && done < max; i-- )
		{
			var wire = component.Wires[i];
			if ( wire is null )
			{
				component.Wires.RemoveAt( i );
				changed = true;
				continue;
			}

			if ( wire.Format >= 1 ) continue;
			if ( !budget.Has() ) break;

			var mark = budget.Mark();
			MigrateWire( component, wire );
			budget.Charge( mark );
			done++;
			changed = true;
		}

		if ( changed ) CircuitSystem.Recount( component );
		return done;
	}

	// Converts one legacy wire to data: prunes it when its pair is gone, keeps the pair when it
	// carries a real stock wire, destroys it when the roots are grouped some other way, adopts it
	// as the roots' group pair otherwise.
	static void MigrateWire( CircuitComponent component, CircuitWire wire )
	{
		var pair = wire.Link;

		// Liveness in legacy terms, before the format changes: a wire whose source or pair is gone
		// is pruned, not resurrected as a data wire.
		var legacyLive = wire.Source.IsValid()
			&& wire.Source.GameObject is { } sourceGo && !sourceGo.IsDestroyed
			&& pair.IsValid() && !pair.IsDestroyed;
		if ( !legacyLive )
		{
			component.Wires.Remove( wire );
			if ( component.WireInto( wire.Input ) is null && CircuitSystem.ResetInput( component, wire.Input ) ) CircuitSystem.MarkDirty( component );
			return;
		}

		var manual = pair.Components.Get<ManualLink>( FindMode.EverythingInSelf );
		var partnerRoot = manual?.Body?.Root;
		var root = component.GameObject.Root;

		wire.Format = 1;
		wire.Link = null;

		// A real stock Sandbox wire rides the pair (a legacy pair Sandbox's wiring stamp hijacked,
		// or a wire between two roots the player also stock-wired): the pair stays, untagged and
		// unstamped. Destroying it would cut the stock wire.
		if ( manual is null || partnerRoot is null ) return;
		if ( !string.IsNullOrEmpty( manual.SignalOutputId ) ) return;

		// The roots are joint-grouped, or a pair other than this one joins them already (another
		// group pair, or a pair an earlier wire of this very migration adopted): the old pair is
		// redundant.
		if ( CircuitGrouping.JointGrouped( root, partnerRoot ) || CircuitGrouping.HasPair( root, partnerRoot, pair ) )
		{
			pair.Destroy();
			return;
		}

		// Adopt the pair as the roots' group pair: the beam goes, the tag and the sentinel stamp
		// go on (so Sandbox's wiring stamp can't hijack it and Circuit's release can find it).
		var beam = pair.Components.Get<CircuitWireBeam>( FindMode.EverythingInSelf );
		if ( beam is not null ) beam.Destroy();

		var partnerManual = manual.Body?.Components.Get<ManualLink>( FindMode.EverythingInSelf );
		pair.Tags.Add( CircuitGrouping.Tag );
		if ( partnerManual is not null )
		{
			partnerManual.GameObject.Tags.Add( CircuitGrouping.Tag );
			CircuitGrouping.Stamp( manual, partnerManual );
			CircuitGrouping.Stamp( partnerManual, manual );
		}
	}

	static CircuitSystemState State() => CircuitSystem.State();
}
