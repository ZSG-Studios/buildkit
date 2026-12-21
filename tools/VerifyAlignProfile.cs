// Editor run_csharp body. Fresh disposable solo Play only. Substitute the same
// ROOT, PID and GUID-N TOKEN as VerifyCircuitTab and COMMAND=run.
// requestMs times only Act. chargedMs is the sole admitted action in its window.
// observedMs includes the frame wait. firstStepMs covers setup, not the request.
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
var meter = AlignServerHost.Meter();
var index = AlignServerHost.Undo();
var tag = ""align_profile_TOKEN_"";
var props = new List<GameObject>();
var ids = new List<Guid>();
GameObject holder = null;
GameObject listener = null;
var start = Vector3.Zero;
var control = Vector3.Zero;
var delta = Vector3.Up * 16f;
var stage = 0;
var started = 0.0;
var report = """";
System.Func<string,string> step = (string command) =>
{
    if (command == ""entry"") return ""entered"";
    if (command == ""cleanup"")
    {
        if (holder.IsValid() && holder.Scene == scene && holder.Parent == listener && holder.Children.Count == 0 &&
            holder.GetComponent<AlignUndoMarker>().IsValid()) holder.Destroy();
        foreach (var go in props)
            if (go.IsValid() && go.Scene == scene && go.Children.Count == 0) go.Destroy();
        if (listener.IsValid() && listener.Scene == scene && listener.Tags.Has(""align_undo"") &&
            listener.GetComponent<AlignUndoListener>().IsValid() &&
            listener.Children.All(x => x == holder) && index.Count <= 1) listener.Destroy();
        return ""released"";
    }
    if (command == ""clean"")
    {
        if (holder.IsValid() || listener.IsValid() || props.Any(x => x.IsValid()) || index.Count != 0 ||
            scene.GetAllObjects(true).Any(x => ids.Contains(x.Id))) return ""wait"";
        return ""clean"";
    }
    if (!pawn.IsValid() || Player.FindLocalPlayer() != pawn || AlignClock.State().Override != null)
        return ""blocked pawn or clock"";
    if (stage == 0)
    {
        if (index.Count != 0 || scene.Children.Any(x => x.Tags.Has(""align_undo"") ||
            (x.Name != null && x.Name.Contains(tag)))) return ""blocked existing state"";
        var setup = AlignClock.Now();
        start = pawn.EyeTransform.Position + Vector3.Up * 640f;
        control = start + Vector3.Right * 128f;
        for (var i = 0; i < 2; i++)
        {
            var go = new GameObject(false, tag + i);
            props.Add(go);
            ids.Add(go.Id);
            go.WorldPosition = i == 0 ? start : control;
            go.Tags.Add(""removable"");
            go.AddComponent<Prop>().Model = Model.Cube;
            go.AddComponent<Rigidbody>().MotionEnabled = false;
            Ownable.Set(go, me);
            go.Enabled = true;
        }
        report = ""fixtureMs="" + (AlignClock.Now() - setup);
        stage = 1;
        return ""wait"";
    }
    for (var i = 0; i < 2; i++)
    {
        var go = props[i];
        if (!go.IsValid() || go.IsDestroyed || go.Id != ids[i] || go.Root != go ||
            go.GetComponent<Ownable>()?.Owner != me || !go.GetComponent<Prop>().IsValid() ||
            go.GetComponent<Rigidbody>().MotionEnabled) return ""fixture changed"";
    }
    if (props[1].WorldPosition.Distance(control) > 0.01f) return ""control moved"";
    var target = props[0];
    if (stage == 1)
    {
        if (target.WorldPosition.Distance(start) > 0.01f || index.Count != 0 ||
            scene.Children.Any(x => x.Tags.Has(""align_undo""))) return ""blocked fixture drift"";
        var request = new AlignActionRequest { Mode = AlignActionMode.Offset, Target = target,
            Constructs = new AlignConstructSet(), Space = AlignSpace.World, OffsetPosition = delta,
            Eye = pawn.EyeTransform.Position };
        var hooks = AlignHost.Hooks();
        var measured = meter.Measured;
        started = AlignClock.Now();
        var action = hooks.Act(me, request);
        var requestMs = AlignClock.Now() - started;
        holder = action.UndoMarker;
        if (!holder.IsValid()) return ""no marker "" + action.Reason + "" requestMs="" + requestMs;
        listener = holder.Parent;
        ids.Add(holder.Id);
        ids.Add(listener.Id);
        report += "" requestMs="" + requestMs + "" chargedMs="" + meter.Requests.Spent;
        if (action.Reason != null || action.Moved != target || action.UndoName != ""#align.undo.offset"" ||
            meter.Measured != measured + 1 || meter.Requests.Items != 1) return ""action or meter mismatch "" + report;
        stage = 2;
        return ""wait"";
    }
    var marker = index.Find(holder);
    var moved = target.WorldPosition - start;
    report += "" observedMs="" + (AlignClock.Now() - started) + "" moved="" + moved + "" control=stationary"";
    if (!marker.IsValid() || marker.OwnerId != me.Id || marker.Count != 1 || !marker.Listed ||
        index.Count != 1 || marker.Restored || moved.Distance(delta) > 0.01f) return ""move mismatch "" + report;
    return ""PASS offset "" + report;
};
return step;
".Replace("align_profile_TOKEN_", "align_profile_" + proof + "_"));
}
if (probe == null) return new {pass=false, error="Align probe unavailable"};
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
