if ( !Game.IsPlaying || !Networking.IsHost || Connection.Local == null ||
    Connection.All.Count() != 1 || Game.ActiveScene?.Name != "testing_scene" ) return "BLOCKED solo testing_scene";
var clock = CircuitClock.State();
var prior = clock.Override;
var state = CircuitChipSystem.State();
var policy = CircuitChipPolicy.Current();
if ( prior != null || state.Machines.Count != 0 || policy.TimePerRunMs != 5f || policy.OpsPerTick != 1200 )
    return "BLOCKED expected idle stock clock, quota and no other chips";
var result = "";
var passed = 0;
foreach ( var count in new int[] { 0, 1, 30, 31, 599, 600, -31 } )
{
    var timeout = count < 0;
    var rounds = Math.Abs( count );
    var stop = timeout || rounds == 600;
    var expectedOps = rounds == 600 ? 1201 : 2 + 2 * rounds;
    var expectedN = rounds == 600 ? 599 : rounds;
    var expectedError = timeout ? "Run time quota exceeded (5 ms) (at line 6)" :
        stop ? "Tick quota exceeded (1200 ops) (at line 4)" : "";
    var go = new GameObject( false, "bk_sg_chip_edges" );
    CircuitChipComponent chip = null;
    try
    {
        chip = go.AddComponent<CircuitChipComponent>();
        chip.Source = "@outputs N After\nevent tick() {\nfor (I = 1, " + rounds + ") {\nN++\n}\nAfter = 1\n}";
        chip.CatalogId = "chip";
        Ownable.Set( go, Connection.Local );
        state.Fresh.Add( chip );
        go.Enabled = true;
        var machine = CircuitChipSystem.Machine( chip );
        if ( machine == null ) result += " install " + count + " " + chip.Error;
        else
        {
            var runtime = machine.Runtime;
            var quota = runtime.Quota;
            var before = runtime.OpsSinceMeasure;
            clock.Override = () => quota.TickOps == 0 ? 100.0 : timeout ? 105.25 : 105.0;
            machine.Fire( "tick", null );
            var n = (double)runtime.Globals[machine.Code.Global( "N" ).Slot];
            var after = (double)runtime.Globals[machine.Code.Global( "After" ).Slot];
            var published = chip.Output( "N" ).Number;
            var tail = chip.Output( "After" ).Number;
            var pending = !stop && before + expectedOps >= CircuitChipMemory.MinOpsBetween ? 0L : before + expectedOps;
            if ( quota.TickOps != expectedOps || runtime.Halted != stop || (runtime.Error ?? "") != expectedError ||
                n != expectedN || after != (stop ? 0.0 : 1.0) || published != (stop ? 0.0 : expectedN) ||
                tail != after || runtime.OpsSinceMeasure != pending )
                result += $" case={count} ops={quota.TickOps} pending={runtime.OpsSinceMeasure} N={n} after={after} published={published}/{tail} error={runtime.Error}";
            else passed++;
        }
    }
    finally
    {
        clock.Override = prior;
        if ( chip.IsValid() )
        {
            state.Fresh.Remove( chip );
            chip.Enabled = false;
        }
        if ( go.IsValid() && !go.IsDestroyed ) go.DestroyImmediate();
        if ( go.IsValid() || state.Machines.Count != 0 || clock.Override != null ) result += " cleanup " + count;
    }
    if ( result != "" ) break;
}
return result == "" && passed == 7 ? "PASS 7 chip boundaries, unpublished partial outputs and cleanup" : "FAIL " + result;
