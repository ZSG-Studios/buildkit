public static class CircuitNativeCapacityTests
{
    const string Code = "@inputs Label:string I1 I2:bool Axis:vector I3 I4 I5 I6 I7:bool I8 I9\n" +
        "@outputs O1 Direction:vector O2 O3:bool O4 Caption:string O5 O6:bool O7 O8 O9\n" +
        "O1 = I1\nO2 = I3\nO3 = I2\nO4 = I4\nO5 = I5\nO6 = I7\nO7 = I6\nO8 = I8\nO9 = I9";

    static CircuitChipRequest Request(CircuitChipComponent chip, string program) => new()
    {
        Caller = Connection.Local, Target = chip, Bundle = new CircuitChipBundle { Source = program }.Pack()
    };

    static CircuitComponent Part(CircuitChipTestRig rig, string id)
    {
        var part = rig.Circuit.Spawn(id);
        Ownable.Set(part.GameObject, Connection.Local);
        return part;
    }

    static ManualLink Connect(Component source, SignalOutput port, string output, Component target, string input)
    {
        var a = new GameObject(source.GameObject, true, "link").AddComponent<ManualLink>();
        var b = new GameObject(target.GameObject, true, "link").AddComponent<ManualLink>();
        a.Body = b.GameObject;
        b.Body = a.GameObject;
        foreach (var end in new[] { a, b })
        {
            end.SignalSource = source;
            end.SignalOutputId = output;
            end.SignalTarget = target;
            end.SignalInputId = input;
        }
        port.Connections.Add(new SignalConnection { Target = target, Input = input });
        return a;
    }

    static SignalOutput[] Slots(CircuitChipComponent c) =>
        new[] { c.Out1, c.Out2, c.Out3, c.Out4, c.Out5, c.Out6, c.Out7, c.Out8 };

    static void Full(CircuitCheck check, CircuitChipTestRig rig)
    {
        var chip = rig.Chip(Code);
        check.Equal("", CircuitChipTestRig.Error(chip), "mixed declarations compile");
        check.True(chip.Running, "full slot fixture running"); if (!chip.Running) return;
        var ports = Slots(chip);
        var sources = new List<CircuitConstant>();
        var sinks = new List<CircuitAddGate>();
        var links = new List<ManualLink>();
        var rows = new List<SignalConnection>();
        for (int i = 0; i < 9; i++)
        {
            var source = (CircuitConstant)Part(rig, "input.constant");
            var sink = (CircuitAddGate)Part(rig, "gate.add");
            sources.Add(source);
            sinks.Add(sink);
            if (i == 8) break;
            links.Add(Connect(source, source.Out, "Out", chip, "In" + (i + 1)));
            links.Add(Connect(chip, ports[i], "Out" + (i + 1), sink, "A"));
            rows.Add(source.Out.Connections.Single());
            rows.Add(ports[i].Connections.Single());
        }
        check.Equal(null, rig.Circuit.Wire(sources[8], "Out", chip, "I9"), "named ninth input");
        check.Equal(null, rig.Circuit.Wire(chip, "O9", sinks[8], "A"), "named ninth output");
        var input = chip.WireInto("I9");
        var output = sinks[8].WireInto("A");
        check.True(input is not null && output is not null && !chip.Ports.FindOutput("O9").Native &&
            CircuitChipPortSpec.NativeName(chip.PortSpec, true, 9) is null &&
            CircuitChipPortSpec.NativeName(chip.PortSpec, false, 9) is null, "ninth is named only");
        for (int pass = 0; pass < 2; pass++)
        {
            if (pass == 1)
            {
                var edit = CircuitChipUploads.Upload(Request(chip, Code + " + 5"));
                check.True(edit.Ok, "code-only upload " + edit.Reason);
                check.True(chip.WireInto("I9") == input && sinks[8].WireInto("A") == output, "same named wires");
            }
            int n = 10 + pass * 20;
            var values = new[] { n+1, 1-pass, n+3, n+4, n+5, n+6, pass, n+8, n+9 };
            var expected = new[] { n+1, n+3, 1-pass, n+4, n+5, pass, n+6, n+8, n+9+5*pass };
            for (int i = 0; i < 9; i++)
            {
                sources[i].Value = values[i];
                rig.Run(1);
            }
            rig.Run(2);
            var actual = Slots(chip);
            for (int i = 0; i < 9; i++)
            {
                var slot = i + 1;
                check.Equal((double)values[i], chip.Input("I" + slot).Number, "input " + slot + " pass " + pass);
                check.Equal((double)expected[i], chip.Output("O" + slot).Number, "output " + slot + " pass " + pass);
                check.Equal((double)expected[i], sinks[i].Output("Out").Number, "receiver " + slot + " pass " + pass);
                if (i == 8) continue;
                check.True(sources[i].Out.Connections.Count == 1 && sources[i].Out.Connections[0] == rows[i*2] &&
                    actual[i].Connections.Count == 1 && actual[i].Connections[0] == rows[i*2+1] &&
                    links[i*2].Active && links[i*2+1].Active && links[i*2].Body.IsValid() && links[i*2+1].Body.IsValid(),
                    "same native pair identities " + slot);
            }
        }
        // All sixteen numbered pairs plus two ordinary Circuit wires are live.
        var request = Request(chip, "@inputs I8\n@outputs O8\nO8 = I8");
        var preview = CircuitChipUploads.Upload(request);
        check.Equal("circuit.refuse.chip_layout", preview.Reason, "all sixteen pairs reviewable");
        if (preview.Reason != "circuit.refuse.chip_layout") return;
        check.True(links.All(x => x.Active && x.Body.IsValid()) && sinks[7].A == 38, "preview is read only");
        var extra = (CircuitAddGate)Part(rig, "gate.add");
        var excess = Connect(chip, chip.Out1, "Out1", extra, "A");
        check.Equal("circuit.refuse.native_links", CircuitNativeReset.Preflight(chip, Connection.Local), "seventeenth pair refused");
        check.Equal("circuit.refuse.native_links", CircuitNativeReset.Commit(chip, Connection.Local, request.NativeReview), "limit rechecked at commit");
        check.True(excess.Active && links.All(x => x.Active && x.Body.IsValid()) && chip.WireInto("I9") == input &&
            sinks[8].WireInto("A") == output, "no partial removal");
        excess.GameObject.DestroyImmediate();
        rig.Run(2);
        CircuitChipUploads.Compiles().Clear();
        var fresh = Request(chip, "@inputs I8\n@outputs O8\nO8 = I8");
        check.Equal("circuit.refuse.chip_layout", CircuitChipUploads.Upload(fresh).Reason, "fresh preview after unplug");
        var policy = CircuitPolicy.Current();
        var cap = policy.RemoveObjectsPerTick;
        var spec = chip.PortSpec;
        var program = chip.Source;
        try
        {
            policy.RemoveObjectsPerTick = 31;
            check.Equal("circuit.refuse.native_links", CircuitNativeReset.Preflight(chip, Connection.Local), "cannot fit even a fresh step");
            policy.RemoveObjectsPerTick = 32;
            var spent = new GameObject(true, "native reset budget control");
            try
            {
                check.Equal(1, CircuitRemoval.Take(new[] { spent }, Connection.Local.Id,
                    CircuitSystem.State().Removal, 32), "consume one object in the same window");
                check.True(spent.IsDestroyed || !spent.IsValid(), "queue control consumed");
                var blocked = CircuitChipUploads.Upload(fresh);
                check.Equal("circuit.refuse.too_fast", blocked.Reason, "31 left, retry next step");
                check.True(chip.Source == program && chip.PortSpec == spec && chip.Running &&
                    links.All(x => x.Active && x.Body.IsValid()) && chip.WireInto("I9") == input &&
                    sinks[8].WireInto("A") == output && sinks[7].A == 38, "no layout or wiring changes on busy");
                if (blocked.Ok) return;
            }
            finally { if (spent.IsValid() && !spent.IsDestroyed) spent.Destroy(); }
            rig.Run(1);
            CircuitChipUploads.Compiles().Clear();
            fresh = Request(chip, "@inputs I8\n@outputs O8\nO8 = I8");
            check.Equal("circuit.refuse.chip_layout", CircuitChipUploads.Upload(fresh).Reason, "fresh review in next step");
            var result = CircuitChipUploads.Upload(fresh);
            check.True(result.Ok, "confirmed sixteen pairs " + result.Reason);
            if (!result.Ok) return;
        }
        finally { policy.RemoveObjectsPerTick = cap; }
        rig.Run(2);
        check.True(links.All(x => !x.IsValid() || x.GameObject.IsDestroyed) &&
            sources.All(x => x.Out.Connections.Count == 0) && Slots(chip).All(x => x.Connections.Count == 0) &&
            sinks.All(x => x.A == 0) && chip.Wires.Count == 0 && sinks[8].WireInto("A") is null, "cleared native and named links");
        Connect(chip, chip.Out1, "Out1", sinks[7], "A");
        chip.In1 = 41;
        rig.Run(2);
        check.True(chip.Output("O8").Number == 41 && sinks[7].A == 41, "fresh mapping delivers");
    }

    public static string Run()
    {
        var check = new CircuitCheck();
        var rig = new CircuitChipTestRig();
        try { Full(check, rig); }
        finally
        {
            CircuitChipUploads.Compiles().Clear();
            rig.Dispose();
        }
        return check.Result();
    }
}
