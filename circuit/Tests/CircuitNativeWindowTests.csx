// EH8. Exercise the generated queue with private budgets and owned roots only.
public static class CircuitNativeWindowTests
{
    static void Reserve( CircuitCheck check, CircuitRemovalQueue q, CircuitTickBudget b, int cap, int count, bool expected, string label )
    {
        var held = q.Draining;
        var ok = q.TryBeginImmediate( b, cap, count );
        try
        {
            check.Equal( expected, ok, label );
            check.Equal( held || ok, q.Draining, label + " guard" );
        }
        finally
        {
            if ( ok ) q.EndImmediate( b, 0 );
        }
        check.Equal( held, q.Draining, label + " release" );
    }

    public static string Run()
    {
        var check = new CircuitCheck();
        var q = new CircuitRemovalQueue();
        var b = new CircuitTickBudget { Name = "removal" };
        var owner = Guid.NewGuid();
        var roots = new List<GameObject>();
        var meter = CircuitTickMeter.State();
        var prior = meter.InTick;
        var clock = CircuitClock.State();
        var previous = clock.Override;
        var now = new double[] { 10 };
        try
        {
            meter.InTick = false;
            clock.Override = () => now[0];
            b.Begin( 1, false );
            Reserve( check, q, null, 32, 1, false, "missing lane" );
            Reserve( check, q, b, 32, 0, false, "no work" );
            Reserve( check, q, b, 32, -1, false, "negative count" );
            Reserve( check, q, b, 31, 32, false, "no whole-root exception for immediate work" );
            check.Equal( 0, b.Items, "refusals uncharged" );
            check.Equal( 1L, b.Windows, "refusals cannot begin a window" );
            Reserve( check, q, b, 32, 32, true, "exact 32 after refusal" );
            Reserve( check, q, b, 32, 1, false, "no spare object" );
            check.Equal( 1, b.Items, "one completed reservation" );
            check.Equal( 0L, q.Taken, "no fake root take" );
            check.Equal( 0L, q.Destroyed, "no fake root destruction" );
            check.Equal( 0L, q.ObjectsDestroyed, "immediate objects are not queued destruction" );

            b.Begin( 1, false );
            Reserve( check, q, b, 32, 30, true, "30 already reserved" );
            Reserve( check, q, b, 32, 2, true, "one pair fits slots 31 and 32" );
            b.Begin( 1, false );
            Reserve( check, q, b, 32, 31, true, "31 already reserved" );
            Reserve( check, q, b, 32, 2, false, "one pair cannot split across windows" );
            Reserve( check, q, b, 32, 1, true, "refused pair did not consume slot 32" );

            // Queue first. A child and its root cost two of the 32 available slots.
            b.Begin( 1, false );
            var first = new GameObject( true, "eh8_window_first" );
            roots.Add( first );
            new GameObject( first, true, "eh8_window_child" );
            check.Equal( 1, q.Take( new[] { first }, owner, b, 32 ), "queue first" );
            check.True( first.IsDestroyed, "queue burst completed" );
            check.Equal( 2L, q.ObjectsDestroyed, "descendant counted" );
            Reserve( check, q, b, 32, 31, false, "queue leaves only 30" );
            Reserve( check, q, b, 32, 30, true, "refusal preserves exact remainder" );
            check.Equal( 2, b.Items, "one root and one immediate charge" );

            // Reserve first. A nested Take may enqueue, but cannot step or drain at End.
            b.Begin( 1, false );
            var second = new GameObject( true, "eh8_window_second" );
            roots.Add( second );
            new GameObject( second, true, "eh8_window_second_child" );
            var active = q.TryBeginImmediate( b, 32, 31 );
            check.True( active, "fresh Begin allows 31" );
            if ( active )
            {
                var mark = CircuitClock.Now();
                try
                {
                    var other = new CircuitTickBudget { Name = "other" };
                    other.Begin( 1, false );
                    q.EndImmediate( other, 0.5 );
                    check.True( q.Draining && other.Items == 0 && other.Pending == 0, "wrong lane cannot end the reservation" );
                    Reserve( check, q, b, 32, 1, false, "nested immediate rejected despite space" );
                    check.Equal( 1, q.Take( new[] { second, second }, owner, b, 32 ), "duplicate root queues once" );
                    check.Equal( 0, q.Step( b, 32 ), "nested Step blocked" );
                    check.True( q.Draining && !second.IsDestroyed && q.IsPending( second ), "outer guard still held" );
                    now[0] += 0.25;
                }
                finally { q.EndImmediate( b, CircuitClock.Now() - mark ); }
            }
            check.True( !q.Draining && q.PendingCount == 1 && !second.IsDestroyed, "End unlocks without draining" );
            check.Equal( 1, b.Items, "nested refusal uncharged" );
            check.Equal( 0.25, b.Spent, "actual elapsed charged once" );
            check.Equal( 0.25, b.Pending, "outside carry" );
            q.EndImmediate( b, 0.5 );
            check.True( b.Items == 1 && b.Spent == 0.25 && b.Pending == 0.25, "duplicate End cannot double charge" );
            check.Equal( 0, q.Step( b, 32 ), "two-object queue root cannot use one slot" );
            Reserve( check, q, b, 32, 1, true, "last slot remains usable" );
            check.Equal( 0, q.Step( b, 32 ), "full cap after immediate work" );
            b.Begin( 1, false );
            check.True( b.Spent == 0.25 && b.Pending == 0, "next window consumes carry once" );
            check.Equal( 2, q.Step( b, 32 ), "deferred whole root fits fresh cap" );
            check.True( second.IsDestroyed && q.PendingCount == 0 && q.OwnerCount == 0, "queue retired" );
            check.True( q.Taken == 2 && q.Destroyed == 2 && q.ObjectsDestroyed == 4, "only actual queue roots counted" );

            b.Begin( 1, true );
            Reserve( check, q, b, 32, 1, false, "catch-up skip" );
            check.True( b.Items == 0 && b.Spent == 0 && b.Pending == 0, "skip and no repeated carry" );
            b.Begin( 1, false );
            b.ChargeMs( 1 );
            Reserve( check, q, b, 32, 1, false, "time exhausted" );
            Reserve( check, q, b, 0, 1, false, "unlimited objects still require time" );
            b.Begin( 0, false );
            Reserve( check, q, b, 0, 33, true, "uncapped above 32" );
            Reserve( check, q, b, -1, 64, true, "negative cap is unlimited" );

            meter.InTick = true;
            b.Begin( 1, false );
            var inside = q.TryBeginImmediate( b, 32, 2 );
            check.True( inside, "in-tick admission" );
            if ( inside )
            {
                var mark = CircuitClock.Now();
                try { now[0] += 0.5; }
                finally { q.EndImmediate( b, CircuitClock.Now() - mark ); }
            }
            check.True( b.Spent == 0.5 && b.Items == 1 && b.Pending == 0, "inside tick charged without carry" );
            b.Begin( 1, false );
            check.Equal( 0.0, b.Spent, "inside tick not billed twice" );
        }
        finally
        {
            clock.Override = previous;
            meter.InTick = prior;
            q.Clear();
            foreach ( var root in roots ) if ( root.IsValid() && !root.IsDestroyed ) root.Destroy();
        }
        return check.Result();
    }
}
