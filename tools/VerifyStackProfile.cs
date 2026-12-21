// Editor run_csharp body. Fresh disposable solo Play only. Substitute the same
// ROOT, PID and GUID-N TOKEN as VerifyCircuitTab and COMMAND=run.
// observedMs includes waiting for the next observation. driverMs is the whole
// Stack fixed-update meter delta. Neither is exclusive per-job CPU time.
var expected = System.IO.Path.Combine(@"__ROOT__", "play", "play.sbproj");
if (System.Environment.ProcessId != __PID__ || Sandbox.Project.Current == null ||
    !string.Equals(System.IO.Path.GetFullPath(expected), System.IO.Path.GetFullPath(Sandbox.Project.Current.ConfigFilePath), StringComparison.OrdinalIgnoreCase))
    return new {pass=false, error="Play project mismatch"};
var proof = "__TOKEN__";
if ("__COMMAND__" != "run" || !Guid.TryParseExact(proof, "N", out var key) || key == Guid.Empty)
    return new {pass=false, error="Requires run and fresh GUID"};
var active = Game.ActiveScene;
var local = Connection.Local;
bool Solo() => Game.IsEditor && Game.IsPlaying && active != null && active == Game.ActiveScene &&
    active.Name == "testing_scene" && local != null && local == Connection.Local && local.IsHost &&
    local.Id != Guid.Empty && Networking.IsHost && Connection.All.Count() == 1;
if (!Solo() || Game.IsMainMenuVisible) return new {pass=false, error="Requires isolated solo testing_scene"};
var menus = active.GetAllComponents<Sandbox.PanelComponent>()
    .Where(p => p.Active && p.GetType().Name == "SpawnMenuHost" && p.Panel != null).ToList();
if (menus.Count != 1 || menus[0].Panel.HasClass("open")) return new {pass=false, error="Requires closed spawn menu"};

// Compile once, before any mutation or measurement. Keep every reference local
// to this invocation. No hooks, persistent clock overrides or player undo entries.
var build = System.Diagnostics.Stopwatch.StartNew();
System.Func<string,string> probe;
using (active.Push())
{
    probe = Game.Scripting.Run<System.Func<string,string>>(@"
var scene = Game.ActiveScene;
var me = Connection.Local;
var pawn = Player.FindLocalPlayer();
var meter = StackTickMeter.State();
var state = StackServerHost.State();
var tag = ""stack_profile_TOKEN_"";
GameObject source = null;
GameObject token = null;
StackUndoBundle bundle = null;
StackJob job = null;
var phases = new StackJobProfile();
StackQueueRunner measuredRunner = null;
var recordedBefore = 0;
StackPlayerState session = null;
StackQueueRunner runner = null;
GameObject undoRoot = null;
var copies = new List<GameObject>();
var welds = new List<GameObject>();
var center = Vector3.Zero;
var stage = 0;
var count = 10;
// Provision both windows before starting the action. No sample construction in fixed update.
for (var i = 0; i < count; i++) phases.Slices.Add(new StackJobSlice());
for (var i = 0; i < meter.Ring.Length; i++) phases.RunnerTicks.Add(new StackRunnerSlice());
var finished = -1;
var placed = 0;
var started = 0.0;
var requestMs = 0.0;
var driverStart = 0.0;
var tick = meter.Ticks;
var report = """";
var stopping = false;
System.Func<string,string> step = (string command) =>
{
    if (command == ""entry"") return ""entered"";
    if (command == ""cleanup"")
    {
        if (measuredRunner.IsValid() && measuredRunner.Profile == phases) measuredRunner.Profile = null;
        if (job != null && job.Profile == phases) job.Profile = null;
        if (source == null) return ""empty"";
        stopping = true;
        if (job != null && !job.Done && job.Source == source) job.Stop();
        if (job != null && job.Source == source)
        {
            foreach (var go in job.Copies())
                if (go.IsValid() && !go.IsDestroyed && !StackRemoval.IsPending(go) &&
                    go.GetComponent<Ownable>()?.Owner == me) go.Destroy();
        }
        if (token.IsValid() && !token.IsDestroyed && StackUndoBundle.Find(token) == bundle) token.Destroy();
        if (source.IsValid() && !source.IsDestroyed) source.Destroy();
        return ""released"";
    }
    if (command == ""clean"")
    {
        if (source.IsValid() || token.IsValid() || copies.Any(x => x.IsValid()) || welds.Any(x => x.IsValid()) ||
            (job != null && job.Copies().Any(x => x.IsValid())) || state.Queue.Count != 0 ||
            state.Owners.Count != 0 || state.JobsByOwner.Count != 0 || StackUndoBundle.Watched() != 0 ||
            StackUndoBundle.Indexed() != 0 || StackRemoval.Queue().PendingCount != 0 ||
            StackRemoval.Queue().OwnerCount != 0) return ""wait"";
        if (session != null)
        {
            if (state.Players.Count != 1 || !state.Players.TryGetValue(me.Id, out var current) ||
                current != session || (session.Active != null && session.Active != job) ||
                session.Starts.Count > 1 || session.Requests.Count > 1 ||
                session.Copies.Any(x => !copies.Contains(x)) || state.Departed().Count != 0) return ""caller changed"";
            if (state.AliveTotal() != 0) return ""live copies"";
            state.Players.Remove(me.Id);
            session = null;
        }
        if (state.Players.Count != 0 || state.Tracked != 0) return ""foreign state"";
        if (runner.IsValid() || undoRoot.IsValid())
        {
            if (runner.IsValid() && !runner.GameObject.IsDestroyed && runner.Scene == scene) runner.GameObject.Destroy();
            if (undoRoot.IsValid() && !undoRoot.IsDestroyed && undoRoot.Scene == scene && undoRoot.Children.Count == 0)
                undoRoot.Destroy();
            return ""wait"";
        }
        return scene.GetAllObjects(false).Any(x => x.Name != null && x.Name.Contains(tag)) ? ""wait"" : ""clean"";
    }
    if (!pawn.IsValid() || Player.FindLocalPlayer() != pawn || StackClock.State().Override != null ||
        StackServerHost.State() != state || state.SandboxLimitsApply != null || state.CountCopies != null)
        return ""blocked pawn, clock or host"";
    if (stage == 0)
    {
        var hooks = StackHost.Hooks();
        if (hooks.Start == null || hooks.Removed == null || hooks.MaxPerStack == null || hooks.MaxPerStack() < count ||
            state.Players.Count != 0 || state.Tracked != 0 || state.Departed().Count != 0 ||
            state.Queue.Count != 0 || state.Owners.Count != 0 || state.JobsByOwner.Count != 0 ||
            StackRemoval.Queue().PendingCount != 0 || StackRemoval.Queue().OwnerCount != 0 ||
            StackRemoval.Queue().Draining || StackUndoBundle.Watched() != 0 || StackUndoBundle.Indexed() != 0 ||
            scene.GetAllObjects(false).Any(x => x.Name != null && x.Name.Contains(tag)))
            return ""blocked existing Stack state or unavailable hooks"";
        var priorRunner = scene.GetAll<StackQueueRunner>().FirstOrDefault();
        if (priorRunner.IsValid() && priorRunner.Profile != null) return ""runner already profiled"";
        var priorRoots = scene.Children.Where(x => x.Tags.Has(StackUndoListener.RootTag)).ToList();
        var fixtureStart = StackClock.Now();
        center = pawn.WorldPosition + Vector3.Up * 900f;
        source = new GameObject(false, tag + ""source"");
        source.WorldPosition = center;
        source.Tags.Add(""removable"");
        source.AddComponent<Prop>().Model = Model.Cube;
        var box = source.AddComponent<BoxCollider>();
        box.Scale = Model.Cube.Bounds.Size;
        box.Center = Model.Cube.Bounds.Center;
        source.AddComponent<Rigidbody>().MotionEnabled = false;
        Ownable.Set(source, me);
        source.Enabled = true;
        var request = StackRequest.From(count, (int)StackDirection.Up, (int)StackSpace.Prop, Vector3.Zero,
            new Angles(0, 15, 0), true, true, (int)StackWeld.Chain, true, false, false, false);
        var events = new StackJobEvents {
            Alive = () => !stopping && source.IsValid() && token.IsValid() && me == Connection.Local &&
                Connection.All.Count() == 1 && Game.ActiveScene == scene,
            Spawned = (GameObject go, int remaining) => { copies.Add(go); bundle.Add(go); },
            Placed = (List<GameObject> batch) => { placed += batch.Count; },
            Finished = (List<GameObject> all) => { finished = all.Count; if (bundle.IsValid()) bundle.Filling = false; }
        };
        var operation = new StackStart { Caller = me, Target = source, Request = request, Events = events };
        report = ""fixtureMs="" + (StackClock.Now() - fixtureStart) + "" | "";
        tick = meter.Ticks;
        driverStart = meter.TotalMs;
        started = StackClock.Now();
        var refusal = hooks.Start(operation);
        requestMs = StackClock.Now() - started;
        if (!priorRunner.IsValid()) runner = scene.GetAll<StackQueueRunner>().FirstOrDefault();
        if (state.Players.TryGetValue(me.Id, out var admitted)) session = admitted;
        if (refusal != null) return ""stack refused "" + refusal.Reason;
        job = session?.Active;
        if (job == null || job.Source != source || job.OwnerId != me.Id || job.Request != request ||
            state.Queue.Count != 1 || state.Queue[0] != job) return ""job identity mismatch"";
        if (job.Profile != null || meter.InTick || meter.Ticks != tick) return ""profile already active or late"";
        measuredRunner = priorRunner.IsValid() ? priorRunner : runner;
        if (!measuredRunner.IsValid() || measuredRunner.Scene != scene || measuredRunner.Profile != null)
            return ""runner identity mismatch"";
        measuredRunner.Profile = phases;
        job.Profile = phases;
        var setup = StackClock.Now();
        bundle = StackUndoBundle.Create(scene);
        token = bundle.Holder;
        if (!priorRoots.Contains(bundle.UndoRoot)) undoRoot = bundle.UndoRoot;
        bundle.OwnerId = me.Id;
        bundle.Filling = true;
        report += ""bundleMs="" + (StackClock.Now() - setup) + "" | "";
        stage = 1;
        return ""wait"";
    }
    if (state.Players.Count != 1 || !state.Players.TryGetValue(me.Id, out var owner) || owner != session ||
        owner.Active != job || owner.Requests.Count != 1 || owner.Starts.Count != 1 ||
        state.Queue.Any(x => x != job) || owner.Copies.Any(x => !copies.Contains(x))) return ""caller changed"";
    if (!source.IsValid() || source.IsDestroyed || source.GetComponent<Ownable>()?.Owner != me ||
        source.WorldPosition.Distance(center) > 0.01f) return ""original changed"";
    if (meter.Ticks <= tick) return ""wait"";
    if (stage == 1 && !job.Done) return ""wait"";
    if (stage == 2 && (copies.Any(x => x.IsValid()) || welds.Any(x => x.IsValid()) || token.IsValid() ||
        StackUndoBundle.Watched() != 0 || StackRemoval.Queue().PendingCount != 0)) return ""wait"";
    var elapsed = StackClock.Now() - started;
    report += (stage == 1 ? ""stack"" : ""undo"") + "" requestMs="" + requestMs + "" observedMs="" + elapsed +
        "" ticks="" + (meter.Ticks - tick) + "" driverMs="" + (meter.TotalMs - driverStart) + "" | "";
    if (!measuredRunner.IsValid() || measuredRunner.Profile != phases || meter != StackTickMeter.State() ||
        meter.InTick || meter.Ticks - tick > meter.Ring.Length || phases.Recorded - recordedBefore != meter.Ticks - tick)
        return ""runner sample missing or expired"";
    var sumMs = 0.0;
    for (var r = recordedBefore; r < phases.Recorded; r++)
    {
        var s = phases.RunnerTicks[r];
        if (s.Tick != tick + (r - recordedBefore) + 1) return ""runner tick mismatch"";
        var back = (int)(meter.Ticks - s.Tick);
        var duration = meter.Ring[(meter.Head + meter.Ring.Length - 1 - back) % meter.Ring.Length];
        var pruneEnd = s.Queued ? s.AfterPrune : s.AfterSync;
        var dispatchEnd = s.Queued ? s.AfterDispatch : pruneEnd;
        var dropEnd = s.Queued ? s.AfterDrop : dispatchEnd;
        if (!(s.Start <= s.AfterPressure && s.AfterPressure <= s.BeforeHost && s.BeforeHost <= s.HostEntry && s.HostEntry <= s.AfterOpen &&
            s.AfterOpen <= s.AfterRemoval && s.AfterRemoval <= s.AfterSweep && s.AfterSweep <= s.AfterCopyWindow &&
            s.AfterCopyWindow <= s.AfterSync && s.AfterSync <= pruneEnd && pruneEnd <= dispatchEnd &&
            dispatchEnd <= dropEnd && dropEnd - s.Start <= duration + 0.0001)) return ""invalid runner boundaries"";
        sumMs += duration;
        report += ""fixed="" + s.Tick + "" totalMs="" + duration + "" catchUp="" + s.CatchUp +
            "" entryBusy="" + s.EntryBusy + "" copySkipped="" + s.CopySkipped + "" turnBusy="" + s.TurnBusy +
            "" queued="" + s.Queued + "" pruned="" + s.Pruned +
            "" entryMs="" + (s.AfterPressure - s.Start) + "" probeMs="" + (s.BeforeHost - s.AfterPressure) +
            "" toHostMs="" + (s.HostEntry - s.BeforeHost) +
            "" openMs="" + (s.AfterOpen - s.HostEntry) + "" removalMs="" + (s.AfterRemoval - s.AfterOpen) +
            "" sweepMs="" + (s.AfterSweep - s.AfterRemoval) + "" copyWindowMs="" + (s.AfterCopyWindow - s.AfterSweep) +
            "" syncMs="" + (s.AfterSync - s.AfterCopyWindow) + "" pruneMs="" + (pruneEnd - s.AfterSync) +
            "" dispatchMs="" + (dispatchEnd - pruneEnd) + "" dropMs="" + (dropEnd - dispatchEnd) +
            "" tailMs="" + (duration - (dropEnd - s.Start)) + "" | "";
    }
    if (Math.Abs(sumMs - (meter.TotalMs - driverStart)) > 0.001) return ""driver total mismatch"";
    recordedBefore = phases.Recorded;
    if (stage == 2)
    {
        measuredRunner.Profile = null;
        return ""PASS 10 roots "" + report;
    }
    if (state.Queue.Count != 0 || !bundle.IsValid() || StackUndoBundle.Find(token) != bundle ||
        bundle.OwnerId != me.Id || bundle.Filling || bundle.Members.Count != count || job.Copies().Count != count ||
        copies.Count != count || placed != count || finished != count || owner.Copies.Count != count ||
        StackRemoval.Queue().PendingCount != 0) return ""incomplete chain "" + copies.Count + ""/"" + placed + ""/"" + finished;
    if (job.Profile != null || phases.Current != null || phases.Used < 1 || phases.Used > count)
        return ""job profile not retired or missing"";
    var lastTick = tick;
    var sampled = 0;
    var matched = 0.0;
    for (var n = 0; n < phases.Used; n++)
    {
        var slice = phases.Slices[n];
        if (slice.Tick <= lastTick || slice.Tick > meter.Ticks || slice.Copies < 1) return ""invalid turn"";
        lastTick = slice.Tick;
        sampled += slice.Copies;
        var age = (int)(meter.Ticks - slice.Tick);
        var fixedMs = meter.Ring[(meter.Head + meter.Ring.Length - 1 - age) % meter.Ring.Length];
        var known = slice.ContinueMs + slice.RoomMs + slice.SpawnMs + slice.WeldMs + slice.CallbacksMs + slice.FinishMs;
        if (!(known >= 0 && known <= slice.TurnMs + 0.0001 && slice.TurnMs <= fixedMs + 0.0001))
            return ""inconsistent phase timing"";
        matched += fixedMs;
        report += ""turn="" + (n + 1) + "" tick="" + slice.Tick + "" copies="" + slice.Copies +
            "" fixedMs="" + fixedMs + "" turnMs="" + slice.TurnMs + "" continueMs="" + slice.ContinueMs +
            "" roomMs="" + slice.RoomMs + "" spawnMs="" + slice.SpawnMs + "" weldMs="" + slice.WeldMs +
            "" callbacksMs="" + slice.CallbacksMs + "" finishMs="" + slice.FinishMs +
            "" turnOtherMs="" + (slice.TurnMs - known) + "" runnerOtherMs="" + (fixedMs - slice.TurnMs) + "" | "";
    }
    if (sampled != count) return ""unmeasured copies"";
    report += ""noTurnTicks="" + (meter.Ticks - tick - phases.Used) +
        "" noTurnMs="" + (meter.TotalMs - driverStart - matched) + "" | "";
    var spacing = Model.Cube.Bounds.Size.z;
    for (var i = 0; i < count; i++)
    {
        var go = copies[i];
        if (!go.IsValid() || go.IsDestroyed || go == source || copies.IndexOf(go) != i ||
            go.Scene != scene || job.Copies()[i] != go || bundle.Members[i] != go || owner.Copies[i] != go ||
            go.GetComponent<Ownable>()?.Owner != me || go.GetComponent<Prop>()?.Model != Model.Cube ||
            go.GetComponent<Rigidbody>()?.MotionEnabled != false) return ""invalid copy "" + i;
        var expectedPosition = center + Vector3.Up * (spacing * (i + 1));
        if (go.WorldPosition.Distance(expectedPosition) > 0.01f ||
            go.WorldRotation.Forward.Distance(Rotation.FromYaw(15f * (i + 1)).Forward) > 0.001f ||
            go.WorldRotation.Up.Distance(Vector3.Up) > 0.001f) return ""placement mismatch "" + i;
        var joints = go.GetComponentsInChildren<FixedJoint>(true).ToList();
        if (joints.Count != 1 || joints[0].Body != (i == 0 ? source : copies[i-1]) ||
            joints[0].EnableCollision) return ""weld mismatch "" + i;
        welds.Add(joints[0].GameObject);
    }
    report += ""rise="" + copies[count-1].WorldPosition.Distance(center) + "" yaw=150 welds="" + welds.Count + "" | "";
    var undo = new UndoEvent { Objects = new List<GameObject> { token } };
    var taken = StackRemoval.Queue().Taken;
    tick = meter.Ticks;
    driverStart = meter.TotalMs;
    started = StackClock.Now();
    var removed = StackUndoBundle.Undone(undo);
    requestMs = StackClock.Now() - started;
    if (removed != 1 || bundle.Members.Count != 0 || StackRemoval.Queue().Taken - taken != count)
        return ""targeted handover failed"";
    stage = 2;
    return ""wait"";
};
return step;
".Replace("stack_profile_TOKEN_", "stack_profile_" + proof + "_"));
}
if (probe == null) return new {pass=false, error="Stack probe unavailable"};
string Invoke(string phase)
{
    using var scope = active.Push();
    return probe(phase);
}
async System.Threading.Tasks.Task NextPlayFrame()
{
    await Game.Scripting.Run<System.Threading.Tasks.Task<int>>(
        "return Game.ActiveScene.GetAllComponents<BuildkitPlayMeter>().Single().NextFrame();")
        .WaitAsync(System.TimeSpan.FromSeconds(2), cancellationToken);
}
// Isolate first-time script compilation from any measured host request.
var compileMs = build.Elapsed.TotalMilliseconds;
await NextPlayFrame();
await NextPlayFrame();
var startFrame = Sandbox.Application.FrameCount;
var watch = System.Diagnostics.Stopwatch.StartNew();
double entryMs = 0, firstStepMs = 0;
var firstStep = true;
var result = "wait";
var cleanup = "scene changed";
try
{
    if (!Solo()) return new {pass=false, error="scene changed before callback"};
    var invocation = System.Diagnostics.Stopwatch.StartNew();
    if (Invoke("entry") != "entered") throw new Exception("Callback unavailable.");
    entryMs = invocation.Elapsed.TotalMilliseconds;
    await NextPlayFrame();
    await NextPlayFrame();
    while (Solo() && !Game.IsMainMenuVisible && menus[0].IsValid() && menus[0].Panel != null &&
        !menus[0].Panel.HasClass("open") && watch.Elapsed.TotalSeconds < 8)
    {
        if (firstStep) invocation.Restart();
        result = Invoke("step");
        if (firstStep)
        {
            firstStepMs = invocation.Elapsed.TotalMilliseconds;
            firstStep = false;
        }
        if (result != "wait") break;
        await NextPlayFrame();
    }
    if (result == "wait") result = "blocked or timed out";
}
finally
{
    if (Solo()) cleanup = Invoke("cleanup");
}
if (cleanup == "released")
{
    var until = watch.Elapsed.TotalSeconds + 2;
    do
    {
        await NextPlayFrame();
        if (!Solo()) break;
        cleanup = Invoke("clean");
    } while (cleanup == "wait" && watch.Elapsed.TotalSeconds < until);
}
return new {pass=result.StartsWith("PASS ") && cleanup=="clean", result, cleanup, compileMs, entryMs, firstStepMs, startFrame, endFrame=Sandbox.Application.FrameCount};
