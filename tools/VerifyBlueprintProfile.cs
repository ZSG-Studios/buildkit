// Editor run_csharp body. Fresh disposable solo Play only. Substitute the same
// ROOT, PID and GUID-N TOKEN as VerifyCircuitTab and COMMAND=run.
// observedMs includes waiting for the next observation. driverMs is the whole
// Blueprint fixed-update meter delta. Neither is exclusive per-job CPU time.
var expected = System.IO.Path.Combine(@"__ROOT__", "play", "play.sbproj");
if (System.Environment.ProcessId != __PID__ || Sandbox.Project.Current == null ||
    !string.Equals(System.IO.Path.GetFullPath(expected), System.IO.Path.GetFullPath(Sandbox.Project.Current.ConfigFilePath), StringComparison.OrdinalIgnoreCase))
    return new {pass=false, error="Play project mismatch"};
var proof = "__TOKEN__";
var pressureTrial = "__COMMAND__" == "pressure";
if ((!pressureTrial && "__COMMAND__" != "run") || !Guid.TryParseExact(proof, "N", out var key) || key == Guid.Empty)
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
var meter = BlueprintTickMeter.State();
var sources = new List<GameObject>();
var copies = new List<GameObject>();
var tag = ""bp_profile_TOKEN_"";
BlueprintCaller session = null;
BlueprintCopyJob copy = null;
BlueprintPasteJob paste = null;
BlueprintClip clip = null;
GameObject token = null;
var stage = 0;
var started = 0.0;
var requestMs = 0.0;
var driverStart = 0.0;
var tick = meter.Ticks;
var lastCopy = -1e9;
var lastPaste = -1e9;
var report = """";
System.Func<string,string> step = (string command) =>
{
    if (command == ""entry"") return ""entered"";
    if (command == ""sample"")
    {
        if (paste == null || stage != 2) return """";
        var d = BlueprintPasteDriver.Find(scene);
        if (!d.IsValid()) return ""missing"";
        return $""tick={meter.Ticks} interval={meter.IntervalMs} before={d.BeforeDriverMs} prior={d.PreviousFixedMs} gap={d.FixedGapMs} skipped={d.Paste.Skipped} prepared={d.PreparedThisTick} read={paste.ReadObjects} spawned={paste.Spawned} turns={d.TurnsThisStep}"";
    }
    if (command == ""cleanup"")
    {
        if (copy != null && !copy.IsDone) copy.Stop();
        if (paste != null && !paste.IsDone) paste.Cancel();
        if (paste != null && !paste.IsCancelled && stage < 3)
        {
            foreach (var go in paste.Roots)
                if (go.IsValid() && !sources.Contains(go) && !BlueprintRemoval.IsPending(go)) go.Destroy();
        }
        foreach (var go in sources) if (go.IsValid()) go.Destroy();
        if (session == null) return ""empty"";
        if (BlueprintCallers.Count() != 1 || BlueprintCallers.For(me) != session ||
            session.LastCopy != lastCopy || session.LastPaste != lastPaste || session.LastUpload != -1e9 ||
            session.Upload.ReservedChars != 0 || session.Download.IsActive ||
            session.CopyJob != null || (session.Job != null && session.Job != paste) ||
            (clip != null && session.Clip != clip)) return ""caller changed"";
        BlueprintCallers.Forget(me);
        return ""released"";
    }
    if (command == ""clean"")
    {
        if (sources.Any(x => x.IsValid()) || copies.Any(x => x.IsValid()) || token.IsValid() ||
            BlueprintCallers.Count() != 0 || BlueprintPasteDriver.Running(scene) != 0 ||
            BlueprintPasteDriver.Queued(scene) != 0 || BlueprintUndoBundle.Watched() != 0 ||
            BlueprintRemoval.Queue().PendingCount != 0) return ""wait"";
        return ""clean"";
    }
    if (!pawn.IsValid() || Player.FindLocalPlayer() != pawn || BlueprintClock.State().Override != null)
        return ""blocked pawn or clock"";
    var center = pawn.WorldPosition + Vector3.Up * 900f;
    if (stage == 0)
    {
        if (BlueprintCallers.Count() != 0 || BlueprintPasteDriver.Running(scene) != 0 ||
            BlueprintPasteDriver.Queued(scene) != 0 || BlueprintUndoBundle.Watched() != 0 ||
            BlueprintRemoval.Queue().PendingCount != 0 || scene.GetAllObjects(false).Any(x => x.Name != null && x.Name.Contains(tag)))
            return $""blocked existing Blueprint state callers={BlueprintCallers.Count()} running={BlueprintPasteDriver.Running(scene)} waiting={BlueprintPasteDriver.Queued(scene)} tokens={BlueprintUndoBundle.Watched()} pending={BlueprintRemoval.Queue().PendingCount}"";
        var fixtureStart = BlueprintClock.Now();
        session = BlueprintCallers.For(me);
        lastCopy = session.LastCopy;
        lastPaste = session.LastPaste;
        for (var i = 0; i < 4; i++)
        {
            var go = new GameObject(false, tag + i);
            sources.Add(go);
            go.WorldPosition = center + Vector3.Right * (i * 72f - 108f);
            go.Tags.Add(""removable"");
            go.AddComponent<Prop>().Model = Model.Cube;
            var box = go.AddComponent<BoxCollider>();
            box.Scale = Model.Cube.Bounds.Size;
            box.Center = Model.Cube.Bounds.Center;
            go.AddComponent<Rigidbody>().MotionEnabled = false;
            Ownable.Set(go, me);
            go.Enabled = true;
        }
        var selection = new BlueprintSelection { Caller = me, Player = pawn, Area = true,
            AreaConnected = false, Point = center, AreaSize = 320f,
            CanAccess = (GameObject root) => sources.Contains(root) && OwnableExtensions.HasAccess(root, me) };
        tick = meter.Ticks;
        driverStart = meter.TotalMs;
        report = ""fixtureMs="" + (BlueprintClock.Now() - fixtureStart) + "" | "";
        started = BlueprintClock.Now();
        var result = BlueprintHost.Hooks().Copy(selection);
        requestMs = BlueprintClock.Now() - started;
        copy = session.CopyJob;
        lastCopy = session.LastCopy;
        if (result.Reason != null || result.Total != 4 || copy == null) return ""copy refused "" + result.Reason;
        stage = 1;
        return ""wait"";
    }
    if (BlueprintCallers.Count() != 1 || BlueprintCallers.For(me) != session ||
        session.LastCopy != lastCopy || session.LastPaste != lastPaste || session.LastUpload != -1e9 ||
        session.Job != paste || (session.CopyJob != null && session.CopyJob != copy) ||
        (clip != null && session.Clip != clip)) return ""caller changed"";
    foreach (var source in sources)
        if (!source.IsValid() || source.IsDestroyed || source.GetComponent<Ownable>().Owner != me) return ""original lost"";
    if (meter.Ticks <= tick) return ""wait"";
    if (stage == 1)
    {
        if (!copy.IsDone) return ""wait"";
        clip = session.Clip;
        if (copy.Refusal != null || clip == null || clip.Data.Count != 4) return ""copy failed "" + copy.Refusal;
        if (!clip.IsReady) return ""wait"";
    }
    if (stage == 2)
    {
        if (!paste.IsDone) return ""wait"";
        if (paste.IsCancelled || paste.Refusal != null || paste.Spawned != 4 || paste.Roots.Count != 4 ||
            paste.OwnerId != me.Id || !token.IsValid()) return ""paste failed "" + paste.Refusal;
        var bundle = BlueprintUndoBundle.Find(token);
        if (!bundle.IsValid() || bundle != paste.Bundle || bundle.OwnerId != me.Id ||
            bundle.Members.Count != 4 || bundle.IsRemoved) return ""bundle mismatch"";
        foreach (var root in paste.Roots)
        {
            if (!root.IsValid() || root.IsDestroyed || BlueprintRemoval.IsPending(root) ||
                root.GetComponent<Ownable>().Owner != me || !root.GetComponent<Prop>().IsValid() ||
                sources.Contains(root) || copies.Contains(root) || !bundle.Members.Contains(root)) return ""foreign member"";
            copies.Add(root);
        }
    }
    if (stage == 3 && (copies.Any(x => x.IsValid()) || token.IsValid() || BlueprintRemoval.Queue().PendingCount != 0))
        return ""wait"";
    var elapsed = BlueprintClock.Now() - started;
    var driver = BlueprintPasteDriver.Find(scene);
    if (!driver.IsValid() || !double.IsFinite(driver.BeforeDriverMs)) return ""no fixed sample"";
    var label = stage == 1 ? ""copy"" : stage == 2 ? ""paste"" : ""undo"";
    report += label + "" requestMs="" + requestMs + "" observedMs="" + elapsed +
        "" ticks="" + (meter.Ticks - tick) + "" driverMs="" + (meter.TotalMs - driverStart) +
        "" beforeDriverMs="" + driver.BeforeDriverMs + "" previousFixedMs="" + driver.PreviousFixedMs +
        "" estimateMs="" + driver.PredictedSliceMs + "" | "";
    if (stage == 3) return ""PASS 4 roots "" + report;
    tick = meter.Ticks;
    driverStart = meter.TotalMs;
    if (stage == 1)
    {
        var request = new BlueprintPasteRequest { Caller = me, Player = pawn, Point = center + Vector3.Up * 400f,
            Frozen = true, KeepConstraints = true, OnUndo = (GameObject go) => { token = go; return go.IsValid(); } };
        started = BlueprintClock.Now();
        var accepted = BlueprintHost.Hooks().Paste(request);
        requestMs = BlueprintClock.Now() - started;
        paste = session.Job;
        lastPaste = session.LastPaste;
        if (accepted.Reason != null || paste == null || accepted.Total != 4) return ""paste refused "" + accepted.Reason;
        stage = 2;
        return ""queued"";
    }
    var undo = new UndoEvent { Objects = new List<GameObject> { token } };
    started = BlueprintClock.Now();
    var removed = BlueprintUndoBundle.Undone(undo);
    requestMs = BlueprintClock.Now() - started;
    if (removed != 1) return ""undo missed bundle"";
    stage = 3;
    return ""wait"";
};
return step;
".Replace("bp_profile_TOKEN_", "bp_profile_" + proof + "_"));
}
if (probe == null) return new {pass=false, error="Blueprint probe unavailable"};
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
var armed = false;
var acted = false;
var samples = new List<string>();
double injectedMs = 0;
// Optional solo-only pressure test. Consume a single measured fraction of one
// real fixed step before Blueprint runs. Never change the driver clock or policy.
using var before = pressureTrial ? active.AddHook(GameObjectSystem.Stage.StartFixedUpdate, -5000, () =>
{
    if (!armed || acted || !Solo()) return;
    acted = true;
    var duration = Math.Clamp(Time.Delta * 850.0, 0, 25);
    var load = System.Diagnostics.Stopwatch.StartNew();
    while (load.Elapsed.TotalMilliseconds < duration) { }
    injectedMs = load.Elapsed.TotalMilliseconds;
}, "Play profile", "One loaded step") : null;
using var after = pressureTrial ? active.AddHook(GameObjectSystem.Stage.FinishFixedUpdate, 11000, () =>
{
    if (armed && acted && samples.Count < 12 && Solo()) samples.Add(Invoke("sample"));
}, "Play profile", "Observe admission") : null;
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
        if (result == "queued") { armed = pressureTrial; result = "wait"; }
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
    armed = false;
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
return new {pass=result.StartsWith("PASS ") && cleanup=="clean", result, cleanup, compileMs, entryMs, firstStepMs, injectedMs, samples, startFrame, endFrame=Sandbox.Application.FrameCount};
