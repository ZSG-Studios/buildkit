// Editor-only, single Buildkit Play session. Do not run during manual play.
var expected = System.IO.Path.Combine( @"__ROOT__", "play", "play.sbproj" );
if ( System.Environment.ProcessId != __PID__ || Sandbox.Project.Current == null ||
    !string.Equals( System.IO.Path.GetFullPath(expected), System.IO.Path.GetFullPath(Sandbox.Project.Current.ConfigFilePath), StringComparison.OrdinalIgnoreCase ) )
    return new { pass = false, error = "Play project mismatch" };
var local = Connection.Local;
var active = Game.ActiveScene;
if ( !Game.IsEditor || !Game.IsPlaying || Game.IsMainMenuVisible || active == null || active.Name != "testing_scene" ||
	local == null || !local.IsHost || !Networking.IsHost || local.Id == Guid.Empty || Connection.All.Count() != 1 )
	return new { pass = false, error = "Requires isolated solo editor testing_scene" };
var command = "__COMMAND__"; // open or close
var proof = "__TOKEN__"; // Fresh GUID on open, same GUID on close.
var hosts = active.GetAllComponents<Sandbox.PanelComponent>()
	.Where(p=>p.Active && p.GetType().Name=="SpawnMenuHost" && p.Panel!=null).ToList();
if (hosts.Count!=1) return new {pass=false,error="Ambiguous SpawnMenuHost"};
var host=hosts[0].Panel;
if (!Guid.TryParseExact(proof,"N",out _) || host.HasClass("open")) return new {pass=false,error="Needs closed spawn menu"};
var token=proof;
using var scope=active.Push();
var tag="fo_native_"+token;
var holder=active.GetAllObjects(false).SingleOrDefault(x=>x.Name==tag);
if(command=="open" && !holder.IsValid())
{
    holder=new GameObject(false,tag);
    holder.NetworkMode=NetworkMode.Never;
    holder.Flags|=GameObjectFlags.NotSaved|GameObjectFlags.NotNetworked;
    var canvas=holder.AddComponent<ScreenPanel>();
    canvas.ZIndex=250;
    canvas.HideInScreenshots=false;
    holder.Enabled=true;
    var frame=canvas.GetPanel().AddChild<Sandbox.UI.Panel>();
    frame.Style.Position=Sandbox.UI.PositionMode.Absolute;
    frame.Style.Right=Sandbox.UI.Length.Pixels(12);
    frame.Style.Width=Sandbox.UI.Length.Pixels(499);
    frame.Style.Height=Sandbox.UI.Length.Percent(96);
    var type=Game.TypeLibrary.GetTypes<Sandbox.UI.Panel>().Single(x=>x.TargetType.Name=="ToolsMenu");
    var menu=type.Create<Sandbox.UI.Panel>();
    frame.AddChild(menu);
    menu.Style.Width=Sandbox.UI.Length.Percent(100);
    menu.Style.Height=Sandbox.UI.Length.Percent(100);
}
if(!holder.IsValid() || holder.NetworkMode!=NetworkMode.Never) return new {pass=false,error="No temporary panel"};
if(command=="close"){holder.Destroy();return new {pass=true};}
var tabs=holder.GetComponent<ScreenPanel>().GetPanel().Descendants.OfType<Sandbox.UI.TabPanel>().Single(x=>x.GetType().Name=="ToolsMenu").TabBar;
var tab=tabs.Tabs.Single(t=>t.UserData is Sandbox.UI.Panel x && x.HasClass("circuit-tab"));
var page=(Sandbox.UI.Panel)tab.UserData;
if(command=="open") tabs.SelectTab(tab);
{
    var native = tabs.Tabs.Single( x => x.UserData is Sandbox.UI.Panel panel && panel.GetType().Name=="ToolsTab" );
    var tools = (Sandbox.UI.Panel)native.UserData;
    var rows = page.Descendants.Where( p=>p.HasClass("ct-row") ).ToList();
    string Caption(Sandbox.UI.Panel p) => p.Descendants.OfType<Sandbox.UI.Label>().FirstOrDefault(l=>l.HasClass("ct-name"))?.Text;
    var rail=page.Descendants.Single(x=>x.HasClass("ct-list"));
    if(command=="scroll") rail.ScrollOffset=new Vector2(0,250);
    if(command.StartsWith("search-")) page.Descendants.OfType<Sandbox.UI.TextEntry>().Single(x=>x.HasClass("ct-filter")).Text=command.Substring(7);
    if(command.StartsWith("entry-"))
    {
        var row=rows.Single(p=>p.HasClass("ct-entry") && Caption(p)==command.Substring(6));
        row.CreateEvent(new Sandbox.UI.MousePanelEvent("onclick",row,"mouseleft"));
    }
    if(command=="native") tabs.SelectTab(native);
    if(command=="circuit") tabs.SelectTab(tab);
    if(command.StartsWith("pick-"))
    {
        var row=rows.Single(p=>p.HasClass("ct-tool") && Caption(p)==command.Substring(5));
        row.CreateEvent(new Sandbox.UI.MousePanelEvent("onclick",row,"mouseleft"));
    }
    var modes=page.Descendants.OfType<Sandbox.UI.Label>().Where(x=>x.HasClass("mode-option")).ToList();
    if(command.StartsWith("mode-"))
    {
        var row=modes.Single(x=>x.Text==command.Substring(5));
        row.CreateEvent(new Sandbox.UI.MousePanelEvent("onclick",row,"mouseleft"));
    }
    var previewSound=page.Descendants.FirstOrDefault(x=>x.HasClass("sound-preview"));
    if(command=="listen")
    {
        if(previewSound==null) return new {pass=false,error="Missing sound preview"};
        previewSound.CreateEvent(new Sandbox.UI.MousePanelEvent("onclick",previewSound,"mouseleft"));
    }
    if(command.StartsWith("district-") || command.StartsWith("sound-"))
    {
        var key=command.Split('-');
        var picker=page.Descendants.Single(p=>p.HasClass("circuit-"+key[0]) && p.IsVisible);
        var row=key[1]=="open" ? picker.Descendants.Single(x=>x.HasClass("choice-toggle"))
            : picker.Descendants.Where(x=>x.HasClass("choice-option")).ElementAt(int.Parse(key[1]));
        row.CreateEvent(new Sandbox.UI.MousePanelEvent("onclick",row,"mouseleft"));
    }
    if(command.StartsWith("sample-"))
    {
        var expectedDistrict=int.Parse(command.Substring(7));
        if(expectedDistrict<0 || expectedDistrict>3) return new {pass=false};
        var receipt=Game.Scripting.Run<string>(@"
            var scene=Game.ActiveScene;
            var player=Player.FindLocalPlayer();
            var gun=player.GetComponent<PlayerInventory>().ActiveWeapon as Toolgun;
            var tool=gun.GetCurrentMode() as CircuitSpawnTool;
            var district="+expectedDistrict+@";
            if(tool.Entry!=""display.sound_emitter"" || tool.Place.District!=district)return ""FAIL wrong picker"";
            if(scene.GetAllComponents<CircuitSoundEmitter>().Any()) return ""FAIL occupied"";
            var eye=player.EyeTransform;
            var surface=new GameObject(true,""fp_surface_""+"""+token+@""");
            surface.NetworkMode=NetworkMode.Never;
            surface.Tags.Add(""world"");
            surface.WorldPosition=eye.Position+eye.Rotation.Forward*42f;
            try
            {
                var point=new ToolMode.SelectionPoint {GameObject=surface,LocalTransform=new Transform(Vector3.Zero, Rotation.LookAt(-eye.Rotation.Forward,eye.Rotation.Up))};
                tool.Spawn(point,tool.Entry,tool.Settings,district);
                var speaker=scene.GetAllComponents<CircuitSoundEmitter>().Single();
                var root=speaker.GameObject;
                root.Name=""fp_speaker_""+"""+token+@""";
                var model=root.GetComponent<ModelRenderer>().Model;
                var valid=model!=null && !model.IsError && model.Name==CircuitField.PathFor(tool.Entry,district)
                    && CircuitDistrict.Read(root)==district && speaker.Owner==Connection.Local && root.GetComponent<BoxCollider>().IsValid();
                return (valid?""PASS "":""FAIL "")+model.Name+"" sound=""+speaker.Sound+"" settings=""+tool.Settings;
            }
            finally{surface.Destroy();}");
        return new {pass=receipt.StartsWith("PASS"),receipt};
    }
    if(command=="drop" || command=="gone")
    {
        var sample=active.GetAllObjects(false).SingleOrDefault(o=>o.Name=="fp_speaker_"+token);
        if(command=="gone") return new {pass=!sample.IsValid()};
        if(!sample.IsValid()) return new {pass=false};
        sample.Destroy();
        return new {pass=true};
    }
    var choices=page.Descendants.Where(x=>x.HasClass("choice-current") || x.HasClass("choice-option"))
        .Select(x=>new {text=(x as Sandbox.UI.Label)?.Text ?? x.Descendants.OfType<Sandbox.UI.Label>().FirstOrDefault(l=>l.HasClass("choice-name"))?.Text,selected=x.HasClass("selected"),w=x.Box.Rect.Width,h=x.Box.Rect.Height}).ToArray();
    if(command=="pad36" || command=="pad96")
    {
        var receipt=Game.Scripting.Run<string>(@"
            var eye=Player.FindLocalPlayer().EyeTransform;
            var front=new Transform(eye.Position+eye.Rotation.Forward*"+command.Substring(3)+@"f,Rotation.LookAt(-eye.Rotation.Forward,eye.Rotation.Up));
            var log="""";
            for(var i=0;i<3;i++)
            {
                var surface=front;
                surface.Position+=eye.Rotation.Right*((i-1)*9f);
                GameObject root;
                if(i==2)
                {
                    root=new GameObject(false,""handle"");
                    root.NetworkMode=NetworkMode.Never;
                    var renderer=root.AddComponent<ModelRenderer>();
                    renderer.Model=CircuitDoorMount.ModelFor(""handle"");
                    root.WorldTransform=CircuitDoorMount.PartPose(surface,""handle"",renderer.Model,0);
                }
                else
                {
                    root=CircuitSpawner.Spawn(new CircuitSpawnRequest {Caller=Connection.Local,Entry=i==0?""input.button"":""input.keypad"",Surface=surface}).Object;
                    Ownable.Set(root,Connection.Local);
                }
                root.Name=""fp_scale_""+"""+token+@"""+i;
                root.Enabled=true;
                if(i!=2) root.NetworkSpawn(true,null);
                var model=root.GetComponent<ModelRenderer>().Model;
                if(model==null || model.IsError || root.WorldScale.Distance(Vector3.One)>.001f)return ""FAIL scale or model"";
                log+=model.Name+"" ""+root.WorldScale+"" "";
            }
            return ""PASS ""+log;");
        return new {pass=receipt.StartsWith("PASS"),receipt};
    }
    if(command=="remove-pad" || command=="pad-clean")
    {
        var roots=active.GetAllObjects(false).Where(x=>x.Name.StartsWith("fp_scale_"+token)).ToList();
        if(command=="pad-clean")return new{pass=roots.Count==0};
        if(roots.Count!=3)return new{pass=false,count=roots.Count};
        foreach(var root in roots) root.Destroy();
        return new {pass=true};
    }
    if(command=="assets")
    {
        var path=System.IO.Path.Combine(@"__ROOT__","circuit","Assets","entity","circuit");
        var failures=new List<string>();
        var count=0;
        foreach(var file in System.IO.Directory.GetFiles(path,"*.prefab"))
        {
            var name=System.IO.Path.GetFileName(file);
            var root=GameObject.GetPrefab("entity/circuit/"+name);
            if(!root.IsValid()){failures.Add(name+" absent");continue;}
            var model=root.GetComponent<ModelRenderer>(true)?.Model;
            var box=root.GetComponent<BoxCollider>(true);
            if(model==null||model.IsError||!model.Name.StartsWith("circuit/field/")||!box.IsValid()){failures.Add(name+" unavailable");continue;}
            var button=name=="circuit_input_button.prefab";
            if(root.WorldScale.Distance(Vector3.One)>.001f || box.Center.Distance(button?new Vector3(.2725f,0,0):model.Bounds.Center)>.001f ||
              box.Scale.Distance(button?new Vector3(2.525f,4.98f,6.06f):model.Bounds.Size)>.001f)
                failures.Add(name+" geometry "+box.Scale+" "+box.Center);
            count++;
        }
        return new {pass=count==25 && failures.Count==0,count,failures};
    }
    var gateName = "gate_"+token;
    var gate = active.GetAllObjects(false).SingleOrDefault(x=>x.Name==gateName);
    if(command=="spawn" && !gate.IsValid())
    {
        var gateId=Game.Scripting.Run<string>(@"
            var eye=Player.FindLocalPlayer().EyeTransform;
            var pose=new Transform(eye.Position+eye.Rotation.Forward*80f,Rotation.LookAt(-eye.Rotation.Forward,eye.Rotation.Up));
            var gate=CircuitSpawner.Spawn(new CircuitSpawnRequest {Caller=Connection.Local, Entry=""gate.add"", Surface=pose}).Object;
            gate.Name="""+gateName+@""";
            Ownable.Set(gate,Connection.Local);
            gate.Enabled=true;
            gate.NetworkSpawn(true,null);
            return gate.Id.ToString();");
        return new {pass=true,gateId};
    }
    var rearName="fp_rear_"+token;
    if(command=="rear")
    {
        var id=Game.Scripting.Run<string>(@"
            var eye=Player.FindLocalPlayer().EyeTransform;
            var pose=new Transform(eye.Position+eye.Rotation.Forward*106f+eye.Rotation.Up*10f,Rotation.LookAt(-eye.Rotation.Forward,eye.Rotation.Up));
            var rear=CircuitSpawner.Spawn(new CircuitSpawnRequest {Caller=Connection.Local, Entry=""display.text_screen"", TvScale=2f, Surface=pose}).Object;
            rear.Name="""+rearName+@""";
            Ownable.Set(rear,Connection.Local);
            rear.Enabled=true;
            rear.NetworkSpawn(true,null);
            return rear.Id.ToString();");
        return new {pass=true,id};
    }
    if(command=="remove-rear")
    {
        var rear=active.GetAllObjects(false).Single(x=>x.Name==rearName);
        rear.Destroy();
        return new {pass=true};
    }
    if(command=="overlap" || command=="edge" || command=="block" || command=="blocked" || command=="unblock")
    {
        if(!gate.IsValid()) return new {pass=false,error="No test gate"};
        var barrierName="fo_wall_"+token;
        var barrier=active.GetAllObjects(false).SingleOrDefault(x=>x.Name==barrierName);
        if(command=="unblock")
        {
            if(!barrier.IsValid() || barrier.NetworkMode!=NetworkMode.Never) return new {pass=false,error="Missing blocker"};
            barrier.Destroy();
            return new {pass=true};
        }
        var verdict=Game.Scripting.Run<string>(@"
            var player=Player.FindLocalPlayer();
            var eye=player.EyeTransform.Position;
            var gun=player.GetComponent<PlayerInventory>().ActiveWeapon as Toolgun;
            var tool=gun.GetCurrentMode() as CircuitWireTool;
            var go=Game.ActiveScene.GetAllObjects(false).Single(x=>x.Name=="""+gateName+@""");
            var part=go.GetComponent<CircuitComponent>();
            var centre=CircuitWireDrawer.Center(go);
            var layout=new CircuitPortCardLayout();
            var cards=new List<CircuitPortMarker>();
            CircuitPortPick.BuildCards(part,cards);
            var height=go.GetComponent<ModelRenderer>().Model.Bounds.Size.z*MathF.Abs(go.WorldTransform.Scale.z)*0.5f;
            layout.Place(cards,centre,height,eye,Game.ActiveScene.Camera.WorldRotation.Up);
            var card=cards.Single(x=>!x.Port.IsInput);
            var point=card.Position+layout.View.Right*(0.46f*CircuitPortCardLayout.CellWidth*layout.Unit);
            var ray=new Ray(eye,(point-eye).Normal);
            if("""+command+@"""==""overlap"")
            {
                var rear=Game.ActiveScene.GetAllObjects(false).Single(x=>x.Name=="""+rearName+@""");
                var back=rear.GetComponent<CircuitComponent>();
                var direct=new Ray(eye,(centre-eye).Normal);
                tool.AimVisibleBody(player,direct);
                if(tool.Aimed!=part)return ""FAIL front"";
                var blank=new Ray(eye,(card.Position-layout.View.Up*(CircuitPortCardLayout.CellHeight*layout.Unit)-eye).Normal);
                foreach(var check in new[]{ray,blank})
                {
                    var hit=Game.ActiveScene.Trace.Ray(eye,check.Project(150f)).IgnoreGameObjectHierarchy(player.GameObject).Run();
                    if(!hit.Hit || hit.GameObject!=rear)return ""FAIL rear placement"";
                    tool.AimVisibleBody(player,check);
                    if(tool.Aimed!=part)return ""FAIL switched to rear"";
                    if(check.Forward==ray.Forward ? tool.AimedPort!=card.Port : tool.AimedPort!=null)return ""FAIL foreground pick"";
                }
                tool.AimStack(player,direct,true);
                if(tool.Aimed!=back)return ""FAIL cycle"";
                tool.AimStack(player,direct,false);
                if(tool.Aimed!=back)return ""FAIL hold"";
                tool.AimStack(player,direct,true);
                if(tool.Aimed!=part)return ""FAIL return"";
                return ""PASS card Out, blank null, front to rear, held, front"";
            }
            if("""+command+@"""==""block"")
            {
                var wall=new GameObject(false,"""+barrierName+@""");
                wall.NetworkMode=NetworkMode.Never;
                wall.WorldPosition=eye+(point-eye)*0.55f;
                wall.AddComponent<BoxCollider>().Scale=new Vector3(4,4,4);
                wall.Enabled=true;
                return ""PASS created"";
            }
            tool.AimVisibleBody(player,new Ray(eye,(centre-eye).Normal));
            if(tool.Aimed!=part)return ""FAIL initial aim"";
            var trace=Game.ActiveScene.Trace.Ray(eye,point).IgnoreGameObjectHierarchy(player.GameObject).Run();
            var blocked="""+command+@"""==""blocked"";
            if(trace.Hit!=blocked || (blocked && trace.GameObject.Name!="""+barrierName+@"""))return ""FAIL unexpected obstruction"";
            tool.AimVisibleBody(player,ray);
            var correct=blocked ? !tool.Aimed.IsValid() && tool.AimedPort is null : tool.Aimed==part && tool.AimedPort==card.Port;
            return (correct?""PASS "":""FAIL "")+""blocked=""+blocked+"" aimed=""+tool.Aimed.IsValid()+"" port=""+(tool.AimedPort?.Id??""none"");");
        return new {pass=verdict.StartsWith("PASS"),verdict};
    }
    if(command=="retire" && gate.IsValid()) gate.Destroy();
    var ports=page.Descendants.Where(x=>x.HasClass("circuit-port-row")).ToList();
    string PortId(Sandbox.UI.Panel row)=>row.Descendants.OfType<Sandbox.UI.Label>().Single(x=>x.HasClass("circuit-port-name")).Text;
    if(command.StartsWith("port-"))
    {
        var row=ports.Single(x=>PortId(x)==command.Substring(5));
        row.CreateEvent(new Sandbox.UI.MousePanelEvent("onclick",row,"mouseleft"));
    }
    if(command=="cancel")
    {
        var row=page.Descendants.Single(x=>x.HasClass("wire-cancel"));
        row.CreateEvent(new Sandbox.UI.MousePanelEvent("onclick",row,"mouseleft"));
    }

    var scriptTag = "fo_"+token;
    if(command=="demo")
    {
        var result=Game.Scripting.Run<string>(@"
            var go=new GameObject(false,"""+scriptTag+@""");
            go.NetworkMode=NetworkMode.Never;
            go.Flags|=GameObjectFlags.NotSaved|GameObjectFlags.NotNetworked;
            var screen=go.AddComponent<ScreenPanel>();
            screen.ZIndex=500;
            screen.HideInScreenshots=false;
            go.Enabled=true;
            var parent=screen.GetPanel();
            var frame=parent.AddChild<Sandbox.UI.Panel>();
            frame.Style.Width=Sandbox.UI.Length.Pixels(650);
            frame.Style.Height=Sandbox.UI.Length.Percent(96);
            frame.Style.FlexDirection=Sandbox.UI.FlexDirection.Column;

            frame.AddClass(""sandbox-light"");
            frame.AddChild<CircuitTab>();
            return go.Id.ToString();");
        return new { pass=true, result };
    }
    var demo=active.GetAllObjects(false).SingleOrDefault(x=>x.Name==scriptTag);
    if(command=="clear" && demo.IsValid() && demo.NetworkMode==NetworkMode.Never) demo.Destroy();
    if(command.StartsWith("width-") && demo.IsValid())
        demo.GetComponent<ScreenPanel>().GetPanel().Children.First().Style.Width=Sandbox.UI.Length.Pixels(float.Parse(command.Substring(6)));
    if(command.StartsWith("demo-open-") && demo.IsValid())
    {
        var key=command.Substring(10);
        var picker=demo.GetComponent<ScreenPanel>().GetPanel().Descendants.Single(p=>p.HasClass("circuit-"+key) && p.IsVisible);
        var row=picker.Descendants.Single(x=>x.HasClass("choice-toggle"));
        row.CreateEvent(new Sandbox.UI.MousePanelEvent("onclick",row,"mouseleft"));
    }
    if(command=="last-sound" || command=="top-sound")
    {
        var lists=page.Descendants.Concat(demo.GetComponent<ScreenPanel>().GetPanel().Descendants)
            .Where(x=>x.HasClass("ct-body")).ToList();
        foreach(var list in lists) list.ScrollOffset=new Vector2(0,command=="last-sound"?1500:0);
        return new {pass=lists.Count==2};
    }
    var labels=tools.Descendants.OfType<Sandbox.UI.Label>().Where(l=>l.IsVisible).Select(l=>l.Text).ToArray();
    var heading=page.Descendants.OfType<Sandbox.UI.Label>().FirstOrDefault(l=>l.HasClass("ct-heading"));
    var b=page.Descendants.Single(x=>x.HasClass("ct-body"));
    return new {pass=true, choices, icon=previewSound?.Descendants.OfType<Sandbox.UI.IconPanel>().FirstOrDefault()?.Text, tabs=tabs.Tabs.Select(t=>t.Text).ToArray(),native=native.Selected, labels,
        choice=modes.Where(x=>x.HasClass("selected")).Select(x=>x.Text).ToArray(),scroll=rail.ScrollOffset.y,gate=gate.IsValid(),ports=ports.Select(PortId).ToArray(),pending=ports.Where(x=>x.HasClass("pending")).Select(PortId).ToArray(), first=rows.FirstOrDefault()?.Box.Rect.Top, count=rows.Count, actions=rows.Where(p=>p.HasClass("ct-tool")).Select(p=>Caption(p)).ToArray(),
        selectedRows=rows.Where(p=>p.HasClass("selected")).Select(p=>Caption(p)).ToArray(),
        heading=heading?.Text, width=page.Box.Rect.Width, children=b.ChildrenCount, demo=demo.IsValid(),
        raw=page.Descendants.OfType<Sandbox.UI.Label>().Count(l=>l.IsVisible && (l.Text??"").Contains("circuit.")) };
}
