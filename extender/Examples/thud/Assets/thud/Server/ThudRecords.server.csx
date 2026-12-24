using Buildkit.Extender;

/// <summary>Raised on the host when something hits harder than anything before it.</summary>
public sealed class ThudRecord
{
	public float Speed { get; set; }
	public string Name { get; set; }
}

public sealed class ThudState
{
	public float Best { get; set; }
}

public static class ThudRecords
{
	public const float MinSpeed = 600f;

	// A script's static class can't hold a changing field, so the value lives in an object.
	private static readonly ThudState state = new ThudState();

	public static void Reset() => state.Best = 0f;

	public static void Hit( Collision collision )
	{
		if ( !Networking.IsHost ) return;

		var speed = System.MathF.Abs( collision.Contact.NormalSpeed );
		if ( speed < MinSpeed || speed <= state.Best ) return;

		var go = collision.Self.GameObject;
		if ( !go.IsValid() ) return;

		state.Best = speed;
		Events.Publish( new ThudRecord { Speed = speed, Name = go.Name } );
	}

	public static void Announce( ThudRecord record )
	{
		HostNotices.SendAll( "thud", $"New crash record: {record.Name} at {record.Speed.FloorToInt()}", 4f );
	}
}
