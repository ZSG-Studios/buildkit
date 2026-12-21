#Requires -Version 7.0
# Offline. Run with pwsh -NoProfile -File tools/Test-BlueprintEdges.ps1.
# Compile both production classes intact. A fresh namespace prevents stale
# Add-Type definitions when running this script twice in one PowerShell host.
$ErrorActionPreference = 'Stop'
$server = Join-Path $PSScriptRoot '../blueprint/Assets/blueprint/Server'
$budget = Get-Content -LiteralPath "$server/BlueprintPasteBudget.server.csx" -Raw
$ring = Get-Content -LiteralPath "$server/BlueprintOwnerRing.server.csx" -Raw
$ns = 'BlueprintEdges_' + [guid]::NewGuid().ToString('N')
$cases = @"
using System;
using System.Collections.Generic;
namespace $ns {
$budget
$ring
public static class EdgeCases
{
    static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    public static int Pressure()
    {
        int checks = 0;
        foreach (double hz in new double[] { 20, 30, 50, 60, 64, 90, 120, 144, 240 })
        {
            var dt = 1000.0 / hz;
            var cap = dt * .8;
            var late = dt * 1.5;
            foreach (var gap in new[] {double.NaN, dt, Math.BitDecrement(late), late, Math.BitIncrement(late)})
            foreach (var prior in new[] {double.NaN, 0, Math.BitDecrement(cap), cap, Math.BitIncrement(cap)})
            foreach (var elapsed in new[] {-dt, 0, cap/2, Math.BitDecrement(cap), cap, Math.BitIncrement(cap)})
            foreach (var forecast in new[] {-dt, 0, cap/2, Math.BitDecrement(cap), cap, Math.BitIncrement(cap)})
            foreach (var catchUp in new[] {false, true})
            {
                var healthy = !catchUp && (double.IsNaN(gap) || gap < late)
                    && (double.IsNaN(prior) || prior < cap)
                    && (elapsed < 0 ? 0 : elapsed) + (forecast < 0 ? 0 : forecast) < cap;
                bool blocked = BlueprintPasteBudget.Pressured(catchUp, dt, gap, prior, elapsed, forecast);
                Require(blocked != healthy, $"Pressure: hz={hz}, gap={gap}, prior={prior}, elapsed={elapsed}, forecast={forecast}, catchUp={catchUp}");
                if (forecast == 0)
                    Require(blocked == BlueprintPasteBudget.Pressured(catchUp,dt,gap,prior,elapsed), "First turn differs from zero forecast");
                checks++;
            }
            Require(!BlueprintPasteBudget.Pressured(false,dt,dt,0,0), "Pressure persisted on healthy recovery");
        }
        foreach (double dt in new[] {double.NaN, double.PositiveInfinity, double.NegativeInfinity, -1, 0})
        foreach (var catchUp in new[]{false,true})
        {
            Require(BlueprintPasteBudget.Pressured(catchUp,dt,90,90,90,90) == catchUp, "Invalid interval changed catch-up policy");
            checks++;
        }
        return checks;
    }

    public static int Fairness()
    {
        var ring = new BlueprintOwnerRing();
        var expected = new List<Guid>();
        var owners = new Guid[128];
        for (int i=0;i<owners.Length;i++) owners[i] = new Guid(i+1,0,0,new byte[8]);
        var random = new Random(65537);
        const int steps=50000;
        for(int step=0;step<steps;step++)
        {
            var id = owners[random.Next(owners.Length)];
            int op = random.Next(10);
            if(step % 4096 == 0) { ring.Clear(); expected.Clear(); }
            else if(op < 4)
            {
                bool fresh = !expected.Contains(id);
                Require(ring.Add(id) == fresh, $"Duplicate join at {step}");
                if(fresh) expected.Add(id);
            }
            else if(op < 7)
            {
                Require(ring.Remove(id) == expected.Remove(id), $"Departure at {step}");
            }
            else if(expected.Count > 0)
            {
                // Rotate the reference list explicitly. A served owner can
                // also depart before the next call, including at wraparound.
                int index = op == 7 ? random.Next(expected.Count) : 0;
                var owner = expected[index];
                ring.Served(owner);
                expected.AddRange(expected.GetRange(0,index+1));
                expected.RemoveRange(0,index+1);
                if(op == 8) { Require(ring.Remove(owner), "Missing served owner"); expected.Remove(owner); }
            }
            ring.Served(Guid.Empty);
            Require(ring.Count == expected.Count && ring.Contains(id)==expected.Contains(id), $"Membership at {step}");
            if(expected.Count == 0) Require(ring.At(0)==Guid.Empty, "Stale empty ring");
            else for(int i=-1;i<=expected.Count;i++)
                if (ring.At(i)!=expected[(i+expected.Count)%expected.Count])
                    throw new InvalidOperationException($"Round order at step {step}, offset {i}");
        }
        return steps;
    }
}
}
"@
$type = Add-Type -TypeDefinition $cases -PassThru | Where-Object Name -eq EdgeCases
$pressure = $type::Pressure()
$turns = $type::Fairness()
"PASS Blueprint offline: $pressure pressure combinations, $turns owner transitions"
