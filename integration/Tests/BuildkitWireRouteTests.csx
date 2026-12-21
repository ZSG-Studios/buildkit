/// <summary>Blueprint preserves paint and reconnects both painted and plain wires to the pasted sources.</summary>
public static class BuildkitWireRouteTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -2 );
		try
		{
			var left = rig.Circuit( "input.constant", new Vector3( -96, 0, 0 ), "bk_paint_left" );
			var right = rig.Circuit( "input.constant", new Vector3( 96, 0, 0 ), "bk_paint_right" );
			var gate = rig.Circuit( "gate.greater", Vector3.Zero, "bk_paint_gate" );
			var lamp = rig.Circuit( "display.lamp", new Vector3( 0, 96, 0 ), "bk_paint_lamp" );
			var painted = CircuitWiring.Link( new CircuitLinkRequest
			{
				Caller = rig.Caller, Source = left, Output = "Out", Target = gate, Input = "A", WirePaint = 6
			} );
			check.True( painted.Ok, "host accepts painted wire " + painted.Reason );
			if ( !painted.Ok ) return check.Result();
			check.Equal( null, rig.Wire( right, "Out", gate, "B" ), "plain input on mixed target" );
			check.Equal( null, rig.Wire( right, "Out", lamp, "On" ), "plain-only target" );
			CircuitSystem.Step( 0 );
			check.True( Connected( gate, "A", left, 6 ) && Connected( gate, "B", right, 0 ) &&
				Connected( lamp, "On", right, 0 ), "original wire sources and paint" );

			var data = rig.Copy( gate.GameObject );
			check.True( data is not null && rig.LastCount == 4, "copy connected assembly " + rig.LastReason );
			if ( data is null || rig.LastCount != 4 ) return check.Result();
			var roots = rig.Paste( new Vector3( 0, 0, 500 ) );
			rig.Track( roots );
			CircuitSystem.Step( 0 );
			CircuitSystem.Step( 0 );
			var a = BuildkitRig.CircuitOn( roots, "bk_paint_left" );
			var b = BuildkitRig.CircuitOn( roots, "bk_paint_right" );
			var mixed = BuildkitRig.CircuitOn( roots, "bk_paint_gate" );
			var plain = BuildkitRig.CircuitOn( roots, "bk_paint_lamp" );
			var ready = roots.Count == 4 && a.IsValid() && b.IsValid() && mixed.IsValid() && plain.IsValid();
			check.True( ready, "paste all four parts " + rig.LastReason );
			if ( !ready ) return check.Result();
			check.True( a != left && b != right && mixed != gate && plain != lamp, "independent pasted parts" );
			check.True( Connected( mixed, "A", a, 6 ) && Connected( mixed, "B", b, 0 ) &&
				Connected( plain, "On", b, 0 ), "paint and default wires remap to the correct pasted sources" );
			var purple = a.GameObject.Id.ToString( "N" ) + ":6";
			var accent = b.GameObject.Id.ToString( "N" ) + ":0";
			check.True( mixed.WirePaints == purple + " " + accent || mixed.WirePaints == accent + " " + purple,
				"mixed target publishes both pasted IDs with their own paint" );
			check.True( plain.WirePaints == "" && plain.WireSources == b.GameObject.Id.ToString(),
				"plain target keeps the original source-list format with its new ID" );
			check.True( Connected( gate, "A", left, 6 ) && Connected( gate, "B", right, 0 ) &&
				Connected( lamp, "On", right, 0 ), "paste leaves original connections intact" );
		}
		finally
		{
			rig.Clean();
		}
		return check.Result();
	}

	static bool Connected( CircuitComponent target, string input, CircuitComponent source, int paint )
	{
		var wire = target.WireInto( input );
		return wire is not null && wire.IsLive && wire.Source == source && wire.Output == "Out" &&
			(wire.Route?.Paint ?? 0) == paint;
	}
}
