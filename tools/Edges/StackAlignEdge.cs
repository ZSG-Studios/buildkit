var scene = Game.ActiveScene;
var me = Connection.Local;
if (scene == null || !Networking.IsHost || me == null || !me.IsHost || Connection.All.Count() != 1 ||
    !Player.FindLocalPlayer().IsValid()) return "BLOCKED solo host required";
var state = StackServerHost.State();
var removal = StackRemoval.Queue();
var undo = AlignServerHost.Undo();
System.Func<bool> idle = () => state.Queue.Count == 0 && state.Players.Count == 0 &&
    state.Tracked == 0 && state.Owners.Count == 0 && state.JobsByOwner.Count == 0 &&
    removal.PendingCount == 0 && removal.OwnerCount == 0 && !removal.Draining &&
    StackUndoBundle.Indexed() == 0 && StackUndoBundle.Watched() == 0 &&
    undo.Count == 0 && undo.QueueLength == 0 && undo.Owners == 0 &&
    !scene.GetAll<AlignUndoMarker>().Any();
if (!idle() || state.SandboxLimitsApply != null || state.CountCopies != null)
    return "BLOCKED existing jobs, overrides or history";
var sg = StackBuildGuard.Current();
var ag = AlignBuildGuard.Current();
var tag = "sg_edge_" + Guid.NewGuid().ToString("N");
var prior = scene.Children.ToList();
GameObject source = null;
GameObject marker = null;
StackJob job = null;
var status = "FAIL incomplete";
var clean = false;
try
{
    source = new GameObject(false, tag);
    source.WorldPosition = new Vector3(0,0,8000);
    source.Tags.Add("removable");
    source.AddComponent<Prop>().Model = Model.Cube;
    var box = source.AddComponent<BoxCollider>();
    box.Scale = Model.Cube.Bounds.Size;
    box.Center = Model.Cube.Bounds.Center;
    source.AddComponent<Rigidbody>().MotionEnabled = false;
    Ownable.Set(source, me);
    source.Enabled = true;
    var hit = new GameObject(source, true, tag + "_hit");
    var spawned = 0;
    var denied = 0;
    var batches = 0;
    var finished = 0;
    GameObject first = null;
    var request = new StackRequest { Count = 3, Freeze = true };
    var events = new StackJobEvents {
        Spawned = (copy,left) => { spawned++; first = copy; },
        Placed = copies => { batches += copies.Count == 1 && copies[0] == first ? 1 : 100; },
        Finished = copies => { finished += copies.Count == 1 && copies[0] == first ? 1 : 100; }
    };
    job = new StackJob(me,source,request,StackServerHost.Placements(source,request),events) { OriginalHit = hit };
    StackBuildGuard.Install((who,go,duplicate) => {
        if (sg != null && !sg(who,go,duplicate)) return false;
        if (who != me || go != hit || !duplicate || spawned == 0) return true;
        denied++;
        return false;
    });
    var done = job.Step(3);
    if (done) job.Step(3);
    StackBuildGuard.Install(sg);
    var stack = done && job.Done && spawned == 1 && denied == 1 && batches == 1 &&
        finished == 1 && job.Copies().Count == 1 && first.IsValid() && first == job.Copies()[0];
    status = $"FAIL Stack done={done} spawned={spawned} denied={denied} placed={batches} finished={finished}";
    if (stack)
    {
        var start = source.WorldPosition;
        var other = first.WorldPosition;
        var move = new AlignActionRequest {
            Mode = AlignActionMode.NudgeMove, Target = source, Constructs = new AlignConstructSet(),
            NudgeStep = 5f, Space = AlignSpace.World, NudgeDirection = AlignNudgeDirection.Up
        };
        var changed = 0;
        AlignBuildGuard.Install((who,go,duplicate) => {
            if (ag != null && !ag(who,go,duplicate)) return false;
            if (who == me && go == source && !duplicate) { changed++; move.Target = first; }
            return true;
        });
        var result = AlignActions.Act(me, move);
        marker = result.UndoMarker;
        var stopped = result.Reason == "align.refuse.no_target" && changed == 1 &&
            move.Target == first && !marker.IsValid() && source.WorldPosition == start &&
            first.WorldPosition == other && idle();
        status = stopped ? "PASS Stack revoked after 1/3 in one slice, Align retarget refused before move" :
            $"FAIL Align reason={result.Reason} changed={changed} marker={marker.IsValid()}";
    }
}
catch (Exception e) { status = "FAIL " + e.Message; }
finally
{
    StackBuildGuard.Install(sg);
    AlignBuildGuard.Install(ag);
    if (marker.IsValid())
    {
        var parent = marker.Parent;
        var entry = marker.GetComponent<AlignUndoMarker>(true);
        if (entry.IsValid()) undo.Forget(entry);
        marker.DestroyImmediate();
        if (parent.IsValid() && !prior.Contains(parent) && parent.Name == "align undo" &&
            !parent.Children.Any()) parent.DestroyImmediate();
    }
    if (job != null)
        foreach (var copy in job.Copies())
            if (copy.IsValid()) copy.DestroyImmediate();
    if (source.IsValid()) source.DestroyImmediate();
    clean = idle() && StackBuildGuard.Current() == sg && AlignBuildGuard.Current() == ag &&
        !source.IsValid() && (job == null || !job.Copies().Any(x => x.IsValid())) &&
        !scene.GetAllObjects(false).Any(x => x.Name != null && x.Name.Contains(tag)) &&
        !scene.Children.Any(x => !prior.Contains(x));
}
return clean ? status + " CLEAN" : "FAIL residue after " + status;
