/// <summary>
/// A ready-made build the in-game helper can place. <see cref="Title"/> and <see cref="Note"/> are
/// phrase keys without the leading #, and <see cref="Parts"/> are the catalogue ids it uses.
/// </summary>
public sealed class CircuitExample
{
	public string Id { get; set; }
	public string[] Parts { get; set; }
	public string Title => "circuit.example." + Id + ".title";
	public string Note => "circuit.example." + Id + ".note";
}

/// <summary>The host's example builder, an object so a script reload keeps it.</summary>
public class CircuitExampleMaker
{
	public virtual void Build( Connection caller, string id ) { }
}

/// <summary>
/// The example builds, and the one call the helper makes to place one. The host builds it in
/// Server/CircuitExampleBuilder.server.csx with the same checks as placing each part by hand.
/// </summary>
public static class CircuitExamples
{
	public const string DoorButton = "door_button";
	public const string RangerLamp = "ranger_lamp";
	public const string FinderAim = "finder_aim";
	public const string ChipCounter = "chip_io";
	public const string SpeakerAnnounce = "speaker_announce";

	static readonly List<CircuitExample> all = new()
	{
		new CircuitExample { Id = DoorButton, Parts = new[] { "input.button", "control.fading_door" } },
		new CircuitExample { Id = RangerLamp, Parts = new[] { "sensor.ranger", "display.lamp", "display.text_screen" } },
		new CircuitExample { Id = FinderAim, Parts = new[] { "sensor.target_finder", "display.lamp", "chip" } },
		new CircuitExample { Id = ChipCounter, Parts = new[] { "input.button", "chip", "display.text_screen", "display.lamp" } },
		new CircuitExample { Id = SpeakerAnnounce, Parts = new[] { "input.button", "display.sound_emitter" } }
	};

	/// <summary>The host's build callback, added when its script loads. Empty on a client.</summary>
	public static readonly List<CircuitExampleMaker> Builders = new();

	/// <summary>The examples whose parts this server allows, in menu order.</summary>
	public static IReadOnlyList<CircuitExample> All() =>
		all.Where( example => !example.Parts.Any( part => CircuitCatalog.IsExcluded( part ) ) ).ToList();

	public static CircuitExample Find( string id ) => All().FirstOrDefault( example => example.Id == id );

	/// <summary>The examples that use a part, for its help page.</summary>
	public static IEnumerable<CircuitExample> For( string catalogId ) => All().Where( example => example.Parts.Contains( catalogId ) );

	/// <summary>
	/// Asks the host to place an example where the local player is looking. The host shows the
	/// success or refusal notice.
	/// </summary>
	public static void Spawn( string id ) => Request( id );

	[Rpc.Host]
	static void Request( string id )
	{
		var caller = Rpc.Caller;
		if ( caller is null || id is null || id.Length > 64 ) return;
		var build = Builders.LastOrDefault();
		if ( build is null )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.unavailable" );
			return;
		}
		build.Build( caller, id );
	}
}
