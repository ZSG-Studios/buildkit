/// <summary>
/// The settings added with the Remote Notifier, the straight-ahead Target Finder and the Vector
/// Thruster survive a Blueprint copy and paste, and the pasted Notifier keeps its wire.
/// </summary>
public static class CircuitAddonsSettingsPasteTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new BuildkitRig( 7 );
		try
		{
			var button = rig.Circuit( "input.button", Vector3.Zero, "bk_set_button" );
			var notifier = (CircuitNotifier)rig.Circuit( "comms.notifier", new Vector3( 80f, 0f, 0f ), "bk_set_notifier" );
			notifier.Message = "Gate open";
			notifier.Others = true;
			check.Equal( null, rig.Wire( button, "Out", notifier, "Send" ), "button wired to Send" );

			var roots = Copy( check, rig, button.GameObject, new Vector3( 0f, 0f, 400f ), 2, "notifier" );
			var pasted = BuildkitRig.CircuitOn( roots, "bk_set_notifier" ) as CircuitNotifier;
			check.True( pasted.IsValid() && pasted != notifier, "a new notifier" );
			if ( pasted.IsValid() )
			{
				check.Equal( "Gate open", pasted.Message, "notice text" );
				check.Equal( true, pasted.Others, "others can subscribe" );
				var wire = pasted.WireInto( "Send" );
				check.True( wire is not null && wire.Source == BuildkitRig.CircuitOn( roots, "bk_set_button" ), "wired to the pasted button" );
			}

			var finder = (CircuitTargetFinder)rig.Circuit( "sensor.target_finder", new Vector3( 300f, 0f, 0f ), "bk_set_finder" );
			finder.TraceOnly = true;
			var finders = Copy( check, rig, finder.GameObject, new Vector3( 300f, 0f, 400f ), 1, "target finder" );
			check.Equal( true, (BuildkitRig.CircuitOn( finders, "bk_set_finder" ) as CircuitTargetFinder)?.TraceOnly, "trace straight ahead only" );

			var thruster = (CircuitVectorThruster)rig.Circuit( "physics.vector_thruster", new Vector3( -300f, 0f, 0f ), "bk_set_thruster" );
			thruster.Thrust = 900f;
			thruster.AtMount = true;
			var thrusters = Copy( check, rig, thruster.GameObject, new Vector3( -300f, 0f, 400f ), 1, "thruster" );
			var copy = BuildkitRig.CircuitOn( thrusters, "bk_set_thruster" ) as CircuitVectorThruster;
			check.Equal( 900f, copy?.Thrust, "thrust" );
			check.Equal( true, copy?.AtMount, "push at mount point" );
		}
		finally { rig.Clean(); }
		return check.Result();
	}

	static List<GameObject> Copy( CircuitCheck check, BuildkitRig rig, GameObject from, Vector3 to, int count, string label )
	{
		check.True( rig.Copy( from ) is not null, label + " copy: " + rig.LastReason );
		var roots = rig.Paste( to );
		check.Equal( count, roots.Count, label + " paste: " + rig.LastReason );
		return roots;
	}
}
