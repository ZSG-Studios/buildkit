#Requires -Version 7.0
# Offline contract tests. Run in a fresh pwsh process. No scene or engine required.
param([string]$Assets)
$ErrorActionPreference = 'Stop'
if (!$Assets) {
    $root = Split-Path -Parent $PSScriptRoot
    $Assets = if (Test-Path "$root/access/Assets/access") { "$root/access/Assets/access" } else { "$root/Assets/access" }
}
$server = Get-Content "$Assets/Server/Access.server.csx" -Raw
$client = Get-Content "$Assets/Shared/AccessWeapons.csx" -Raw
function Get-ContractBlock($source,$signature) {
    $i = $source.IndexOf($signature,[StringComparison]::Ordinal)
    if ($i -lt 0) { throw "Missing production contract $signature" }
    $end = $source.IndexOf('{',$i)
    $depth = 0
    do {
        if ($source[$end] -eq '{') { $depth++ }
        if ($source[$end] -eq '}') { $depth-- }
        $end++
    } while ($depth -gt 0 -and $end -lt $source.Length)
    if ($depth) { throw "Incomplete production contract $signature" }
    $source.Substring($i,$end-$i)
}
$rules = @(
    'using System; using System.Collections.Generic;'
    (Get-Content "$Assets/Shared/AccessGameItems.csx" -Raw)
    (Get-ContractBlock $server 'public sealed class AccessRate')
    (Get-ContractBlock $server 'public sealed class AccessHold')
    (Get-ContractBlock $client 'public sealed class AccessPressLatch')
    (Get-ContractBlock $client 'public sealed class AccessHackFeedback').Replace((Get-ContractBlock $client 'public void Play( float value )'),'')
    'public sealed class SoundHandle { public void Stop() {} }'
    'public sealed class Probe {'
    ([regex]::Match($client, 'static bool Available\( BaseSandboxWeapon weapon \)\s*=>[^;]+;').Value)
    ($client -split '\r?\n' | Where-Object { $_.Contains('public static float Fraction(') })
    (Get-ContractBlock $client 'public void ShowProgress(')
    (Get-ContractBlock $client 'public void Receive(')
) -join [Environment]::NewLine
# Keep production input, receipt and display logic. Stand-ins only record UI and clock effects.
$rules += @"
    public class BaseSandboxWeapon { public bool Active=true, IsProxy=false; }
    public sealed class AccessLockpickWeapon : BaseSandboxWeapon {}
    public sealed class AccessHackpadWeapon : BaseSandboxWeapon {}
    class Feedback { public void Play(float value){} }
    class Node { public Node Style => this; public int Display; public float Width; public string Text; }
    static class DisplayMode { public const int Flex=1,None=0; }
    static class Length { public static float Percent(float value)=>value; }
    static class Time { public const double NowDouble=40; }
    static class Color { public const int Green=1; }
    static class AccessDisplay { public static string Phrase(string key,string text)=>text; }
    static class Notices { public static int count; public static void AddNotice(string icon,int color,string text,int seconds){count++;} }
    Probe LocalPlayer(BaseSandboxWeapon weapon)=>this;
    bool IsValid()=>true;
    const int Denied=0;
    string Phrase(string key,string text)=>text;
    Node track=new(),fill=new(),label=new();
    int shown=-2,percent;
    bool Retired=false;
    string caption,cancel;
    Feedback feedback=new();
    AccessPressLatch press=new();
    double showCompleteUntil;
    static int checks;
    static void Check(bool ok,string reason){checks++; if(!ok) throw new Exception(reason);}
    public static int Run(){
        checks=0; Notices.count=0;
        var p=new Probe();
        var l=p.press;
        Check(!l.Start(true),"held during equip");
        l.End(true);
        Check(!l.Start(false)&&!l.Start(true),"missing edge");
        l.End(true);
        Check(l.Start(true),"fresh press");
        var old=l.Current;
        for(int i=0;i<1024;i++) Check(!l.Start(true)&&l.Current==old,"repeat press");
        Check(l.End(false)==old&&!l.Start(true)&&!l.Accepts(old),"cancel while down");
        l.End(true); Check(l.Start(true)&&old!=l.Current,"new press identity");
        var w=new AccessHackpadWeapon();
        p.Receive(w,Guid.Empty,1); p.Receive(w,old,1);
        w.Active=false; p.Receive(w,l.Current,1); w.Active=true;
        w.IsProxy=true; p.Receive(w,l.Current,1); w.IsProxy=false;
        Check(Notices.count==0&&l.Current!=Guid.Empty,"invalid receipts");
        var id=l.Current;
        var release=AccessGameItems.Restrict(new[]{"hackpad"});
        try { p.Receive(w,id,1); Check(Notices.count==0&&l.Accepts(id),"revoked receipt"); }
        finally { release(); }
        p.Receive(w,id,.759f); Check(p.percent==75,"receipt percent truncation");
        p.Receive(w,id,1); p.Receive(w,id,-1); p.Receive(w,id,1);
        Check(Notices.count==1&&l.Current==Guid.Empty&&p.showCompleteUntil==40.45,"terminal replay");
        l.End(true); l.Start(true); p.Receive(w,l.Current,float.NaN);
        Check(Notices.count==2&&p.showCompleteUntil==0&&l.Current==Guid.Empty,"invalid completion");
        foreach(bool hack in new[]{false,true}){
            int seconds=hack?5:3;
            var h=new AccessHold();
            float previous=0;
            for(int i=0;i<seconds*8;i++){
                float v=h.Advance(2+i/8d,hack);
                Check(v>previous&&v<1,"hold progress"); previous=v;
            }
            Check(h.Advance(Math.BitDecrement(2d+seconds),hack)<1,"early success");
            Check(h.Advance(2+seconds,hack)==1&&h.Advance(2+seconds,hack)<0,"exact deadline once");
            foreach(double invalid in new[]{double.NaN,double.NegativeInfinity,double.PositiveInfinity,-1,Math.BitIncrement(.4)}){
                h=new AccessHold(); h.Advance(0,hack);
                Check(h.Advance(invalid,hack)<0&&h.Advance(.1,hack)<0,"time discontinuity");
            }
            h=new AccessHold(); h.Advance(0,hack);
            Check(h.Advance(.4,hack)>0&&h.Advance(.5,!hack)<0,"gap boundary and weapon swap");
            h=new AccessHold(); h.Advance(0,hack); h.Cancel();
            Check(h.Advance(.1,hack)<0,"cancel cannot resume");
            p=new Probe();
            for(int v=0;v<=100;v++){
                p.ShowProgress(hack,v);
                Check(p.track.Display==1&&p.fill.Width==v&&p.label.Text.Contains(v+"%")&&Math.Abs(Fraction(v)-v/100f)<.00001,"display "+v);
            }
            p.ShowProgress(hack,-1); Check(p.track.Display==0&&!p.label.Text.Contains("%"),"clear display");
        }
        Check(Fraction(int.MinValue)==0&&Fraction(int.MaxValue)==1,"screen clamp");
        var cue=new AccessHackFeedback();cue.Begin();
        Check(cue.Cue(0,1)==0&&cue.Cue(float.NaN,1)==0&&cue.Cue(2,1)==0,"invalid cue");
        float q=cue.Cue(.25f,2);
        Check(q>0&&cue.Cue(.25f,3)==0&&cue.Cue(.75f,4)>q&&cue.Cue(.5f,5)==0,"cue progression");
        Check(cue.Cue(1,6)>0&&cue.Cue(-1,7)==0,"cue terminal");
        var rate=new AccessRate();
        Check(rate.TryUse(id,0,1)&&!rate.TryUse(id,.999,1)&&rate.TryUse(old,.999,1)&&rate.TryUse(id,1,1),"rate isolation");
        var rewind = new AccessRate();
        Check(rewind.TryUse(id, 2, 2) && rewind.TryUse(id, 2.8, 2), "fill rate window");
        Check(rewind.TryUse(id, 2.4, 2) && !rewind.TryUse(id, 2.4, 2), "drop future sample only");
        foreach (double bad in new[]{double.NaN, double.NegativeInfinity, double.PositiveInfinity})
            Check(!rewind.TryUse(id, bad, 2) && !rewind.TryUse(id, 2.5, 2), "invalid clock leaves window intact");
        return checks;
    }
}
"@
Add-Type -TypeDefinition $rules
"PASS Access logic: $([Probe]::Run()) checks"
function Get-UniqueChild($node,$name) {
    $items = @($node.Children | Where-Object Name -CEQ $name)
    if ($items.Count -ne 1) {throw "Expected one $name below $($node.Name)"}
    $items[0]
}
function Read-Asset($name) {
    Get-Content -LiteralPath "$Assets/weapons/$name" -Raw | ConvertFrom-Json -Depth 100
}
foreach($name in 'lockpick','hackpad','tablet','keys') {
    $sent = Read-Asset "$name.sent"
    $weapon = (Read-Asset "$name.prefab").RootObject
    $type = if ($name -eq 'hackpad') {'AccessHackpadWeapon'} elseif ($name -eq 'tablet') {'AccessTabletWeapon'} elseif ($name -eq 'keys') {'AccessKeysWeapon'} else {'AccessLockpickWeapon'}
    $entry = @($weapon.Components | Where-Object __type -CEQ $type)
    if ($entry.Count -ne 1 -or !$entry[0].__enabled -or $sent.Prefab -cne "access/weapons/$name.prefab" -or
        $entry[0].ViewModelPrefab.prefab -cne "access/weapons/${name}_vm.prefab" -or
        $entry[0].WorldModelPrefab.prefab -cne "access/weapons/${name}_wm.prefab") { throw "Bad $name registration" }
    $view = (Read-Asset "${name}_vm.prefab").RootObject
    $world = (Read-Asset "${name}_wm.prefab").RootObject
    $arms = Get-UniqueChild $view 'access_grip_arms'
    $driver = Get-UniqueChild $view 'access_grip_driver'
    if (!$driver.Components[0].CreateBoneObjects -or !$driver.Components[0].__guid -or
        $arms.Components[0].BoneMergeTarget.component_id -ne $driver.Components[0].__guid) {throw "Bad $name bone binding"}
    $hold = $driver
    while ($hold.Name -cne 'hold_R' -and $hold.Children.Count -eq 1) { $hold=$hold.Children[0] }
    $item = Get-UniqueChild $hold 'access_grip_item'
    $model = "access/field/$name.vmdl"
    if ($hold.Name -cne 'hold_R' -or $item.Components[0].Model -cne $model -or
        (Get-UniqueChild $world 'access_world_item').Components[0].Model -cne $model -or
        !(Test-Path "$Assets/field/$name.vmdl")) {throw "Bad $name model binding"}
    if ($name -eq 'hackpad') {
        foreach ($strip in 'access_track','access_charge','access_scan') {
            $render = (Get-UniqueChild $item $strip).Components[0]
            if ($render.__type -cne 'Sandbox.ModelRenderer' -or !$render.RenderOptions.OverlayLayer) {throw "Bad $strip renderer"}
        }
    }
    if ($name -eq 'keys') {
        foreach ($parent in $item,(Get-UniqueChild $world 'access_world_item'),(Get-UniqueChild $weapon 'keys_dropped')) {
            $tag = Get-UniqueChild $parent 'access_keys_fob'
            $spare = Get-UniqueChild $parent 'access_keys_spare'
            if ($tag.Position -eq $spare.Position -or $tag.Components[0].Model -cne 'access/field/keys_fob.vmdl' -or
                $spare.Components[0].Model -cne 'access/field/keys_spare.vmdl') {throw 'Bad hanging key attachment'}
        }
    }
    "PASS $name registration, world and viewmodel bindings"
}
