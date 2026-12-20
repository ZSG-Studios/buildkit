/// <summary>
/// Networked-object counts for the wires-are-data design (spec section 4, adjusted for what Circuit
/// C2 landed): 100 plates, each with 20 gates welded to it and chained by wires, plus 10 wires
/// between plates. A wire creates no object at all; the only objects Circuit still makes are one
/// group pair per unordered pair of wired roots that joints don't already join — and those pairs are
/// NotNetworked and NetworkMode.Never, so the networked circuit_link count is zero (it was 3,800
/// networked link objects for 1,900 wires before C2). Within a plate the welded gates are already one
/// contraption to Circuit (joint-grouped), so only the 10 cross-plate wires make pairs: 20 objects in
/// all, none networked. A chain stack of 10 makes one constraint per copy. Holograms per chip are
/// reported, never asserted.
/// </summary>
public static class BuildkitNetObjectTests
{
	const int Plates = 100;
	const int GatesPerPlate = 20;
	const int CrossWires = 10;

	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( 7 );
		var scene = Game.ActiveScene;
		var existing = scene.GetAllObjects( false ).ToHashSet();
		var componentCap = CircuitPolicy.Current().MaxComponentsPerPlayer;
		var wireCap = CircuitPolicy.Current().MaxWiresPerPlayer;
		var groupingCap = CircuitPolicy.Current().GroupChecksPerTick;
		try
		{
			// Counts only: lift the caps one owner would hit, so every gate goes live.
			CircuitPolicy.Current().MaxComponentsPerPlayer = 0;
			CircuitPolicy.Current().MaxWiresPerPlayer = 0;
			CircuitPolicy.Current().GroupChecksPerTick = 0;

			// 100 plates, 20 welded gates each, chained by wires within the plate.
			var firstGates = new List<CircuitComponent>();
			var lastGates = new List<CircuitComponent>();
			for ( var p = 0; p < Plates; p++ )
			{
				var plate = rig.Prop( new Vector3( (p % 10) * 2000f, (p / 10) * 2000f, 800f ), "bk_net_plate" );
				CircuitComponent previous = null;
				for ( var g = 0; g < GatesPerPlate; g++ )
				{
					var gate = rig.Circuit( "gate.add", new Vector3( (p % 10) * 2000f + g * 60f, (p / 10) * 2000f, 800f ), "bk_net_gate" );
					Weld( gate.GameObject, plate );
					if ( g == 0 ) firstGates.Add( gate );
					if ( previous is not null )
					{
						var refused = rig.Wire( previous, "Out", gate, "A" );
						if ( refused is not null )
						{
							check.True( false, "wiring within the plate: " + refused );
							return check.Result();
						}
					}

					previous = gate;
				}

				lastGates.Add( previous );
			}

			// 10 wires between plates: gate to gate across plate boundaries (not jointed, so these
			// are the only wires a group pair is made for).
			for ( var w = 0; w < CrossWires; w++ )
			{
				var refused = rig.Wire( lastGates[w], "Out", firstGates[(w + 1) % Plates], "A" );
				if ( refused is not null )
				{
					check.True( false, "wiring between plates: " + refused );
					return check.Result();
				}
			}

			// The counts. Networked means neither NotNetworked nor NetworkMode.Never: on the harness
			// nothing is sent anywhere, but the flags say what a real server would network.
			var tagged = 0;
			var taggedNetworked = 0;
			var linkObjects = 0;
			var linkNetworked = 0;
			foreach ( var go in scene.GetAllObjects( false ) )
			{
				if ( go.IsDestroyed || existing.Contains( go ) ) continue;

				var networked = (go.Flags & GameObjectFlags.NotNetworked) == 0 && go.NetworkMode != NetworkMode.Never;
				if ( go.Tags.Has( CircuitGrouping.Tag ) )
				{
					tagged++;
					if ( networked ) taggedNetworked++;
				}

				if ( go.Name == CircuitGrouping.ObjectName )
				{
					linkObjects++;
					if ( networked ) linkNetworked++;
				}
			}

			check.Equal( CrossWires * 2, tagged, "only the cross-plate wires made a group pair (two objects each); the welded plates' wires made none" );
			check.Equal( CrossWires * 2, linkObjects, "every group-pair object is a circuit_link, two per pair" );
			check.Equal( 0, taggedNetworked, "no group-pair object is networked" );
			check.Equal( 0, linkNetworked, "the networked circuit_link count is zero (3,800 before wires became data)" );

			// At most one tagged, stamped pair per unordered pair of wired roots: for each cross-plate
			// wire, exactly one pair object under each root, pointing at the other.
			for ( var w = 0; w < CrossWires; w++ )
			{
				var from = lastGates[w].GameObject.Root;
				var to = firstGates[(w + 1) % Plates].GameObject.Root;
				check.True( CircuitGrouping.HasPair( from, to, null ), "a group pair joins the cross-plate pair" );
				check.Equal( 1, PairsUnder( from, to ), "exactly one pair object sits under the target root" );
				check.Equal( 1, PairsUnder( to, from ), "and one under the source root" );
			}

			// A chain stack of 10: one constraint per copy, nothing else.
			var source = rig.Prop( new Vector3( -800f, 0f, 800f ), "bk_net_stack" );
			var request = new StackRequest { Count = 10, Weld = StackWeld.Chain, Freeze = true };
			var job = new StackJob( rig.Caller, source, request, StackServerHost.Placements( source, request ), null );
			for ( var i = 0; i < 40 && !job.Done; i++ ) job.Step( 10 );
			var copies = job.Copies().Where( x => x.IsValid() ).ToList();
			rig.Track( copies );
			check.Equal( 10, copies.Count, "the chain stack placed 10 copies" );
			check.Equal( 10, Welds( copies ), "a chain stack makes one constraint per copy" );

			// Holograms per chip: one chip makes eight, as the crowd spec's busy chip would. Reported,
			// never asserted (Bytes are never asserted either).
			var bundle = new CircuitChipBundle
			{
				Source = "@name NetChip\n@persist Made\nevent tick() {\nif (Made == 0) {\nholoCreate(1)\nholoCreate(2)\nholoCreate(3)\nholoCreate(4)\nholoCreate(5)\nholoCreate(6)\nholoCreate(7)\nholoCreate(8)\nMade = 1\n}\n}"
			};
			var chip = rig.Chip( bundle, new Vector3( -800f, 200f, 800f ), "bk_net_chip" );
			check.True( chip.Running, "the hologram chip runs: " + chip.Error );
			for ( var i = 0; i < 3; i++ ) CircuitSystem.Step( 0.015f );
			Log.Info( $"[buildkit net] networked circuit_link={linkNetworked} (tagged pair objects {tagged}, all unnetworked), gates={Plates * GatesPerPlate}, stack copies={copies.Count} with {Welds( copies )} constraints, holograms per chip={CircuitChipSystem.HologramsOf( rig.Caller )}" );
		}
		finally
		{
			CircuitPolicy.Current().MaxComponentsPerPlayer = componentCap;
			CircuitPolicy.Current().MaxWiresPerPlayer = wireCap;
			rig.Clean();
			CircuitPolicy.Current().GroupChecksPerTick = groupingCap;
		}

		return check.Result();
	}

	// The stock weld shape: a tagged holder under the gate with the joint, aimed at the plate.
	static void Weld( GameObject gate, GameObject plate )
	{
		var holder = new GameObject( gate, false, "weld" );
		holder.Tags.Add( "constraint" );
		var joint = holder.AddComponent<FixedJoint>();
		joint.Body = plate;
		holder.Enabled = true;
	}

	// Tagged group-pair objects under <paramref name="under"/> whose partner sits under
	// <paramref name="otherRoot"/>.
	static int PairsUnder( GameObject under, GameObject otherRoot )
	{
		var count = 0;
		foreach ( var child in under.Children )
		{
			if ( !child.IsValid() || !child.Tags.Has( CircuitGrouping.Tag ) ) continue;
			var body = child.Components.Get<ManualLink>( FindMode.EverythingInSelf )?.Body;
			if ( body.IsValid() && body.Root == otherRoot ) count++;
		}

		return count;
	}

	static int Welds( List<GameObject> roots ) => roots.Sum( x => x.Components.GetAll<FixedJoint>( FindMode.EverythingInSelfAndDescendants ).Count() );
}
