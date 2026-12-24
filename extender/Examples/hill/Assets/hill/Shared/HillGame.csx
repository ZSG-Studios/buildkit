using Buildkit.Extender;

/// <summary>Raised on the host when a round ends with a winner, for other addons to reward.</summary>
public sealed class HillWon
{
	public Connection Winner { get; set; }
	public int Score { get; set; }
}

/// <summary>
/// King of the hill: stand alone on the hill to score. Countdown, round, result, repeat. The host runs the
/// round; clients only see the synced values and the notices.
/// </summary>
public sealed class HillGame : Component
{
	public const int Waiting = 0;
	public const int Playing = 1;
	public const int Finished = 2;

	public const float Radius = 120f;
	public const float WaitSeconds = 5f;
	public const float RoundSeconds = 60f;
	public const float ResultSeconds = 8f;

	[Sync( SyncFlags.FromHost )] public int Phase { get; set; }
	[Sync( SyncFlags.FromHost )] public float SecondsLeft { get; set; }

	private readonly Dictionary<System.Guid, int> scores = new Dictionary<System.Guid, int>();
	private float sincePoint;

	protected override void OnStart()
	{
		if ( Networking.IsHost ) Begin( Waiting );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;

		SecondsLeft -= Time.Delta;

		if ( Phase == Playing ) Score();
		if ( SecondsLeft > 0f ) return;

		if ( Phase == Waiting ) Begin( Playing );
		else if ( Phase == Playing ) Begin( Finished );
		else Begin( Waiting );
	}

	private void Begin( int phase )
	{
		Phase = phase;

		if ( phase == Waiting )
		{
			SecondsLeft = WaitSeconds;
			scores.Clear();
			Tell( "Get to the hill! The round starts soon." );
		}
		else if ( phase == Playing )
		{
			SecondsLeft = RoundSeconds;
			sincePoint = 0f;
			Tell( "Go! Hold the hill alone to score." );
		}
		else
		{
			SecondsLeft = ResultSeconds;
			Finish();
		}
	}

	private void Score()
	{
		sincePoint += Time.Delta;
		if ( sincePoint < 1f ) return;
		sincePoint -= 1f;

		Player alone = null;
		var onHill = 0;

		foreach ( var player in Scene.GetAllComponents<Player>() )
		{
			var offset = player.WorldPosition - WorldPosition;
			if ( offset.WithZ( 0f ).Length > Radius || System.MathF.Abs( offset.z ) > Radius ) continue;

			onHill++;
			alone = player;
		}

		if ( onHill != 1 ) return;

		var owner = alone.Network.Owner;
		if ( owner is null ) return;

		scores.TryGetValue( owner.Id, out var points );
		scores[owner.Id] = points + 1;
	}

	private void Finish()
	{
		Connection winner = null;
		var best = 0;

		foreach ( var connection in Connection.All )
		{
			if ( !scores.TryGetValue( connection.Id, out var points ) || points <= best ) continue;
			winner = connection;
			best = points;
		}

		if ( winner is null )
		{
			Tell( "Nobody held the hill." );
			return;
		}

		Tell( $"{winner.DisplayName} wins with {best} points!" );
		Events.Publish( new HillWon { Winner = winner, Score = best } );
	}

	private void Tell( string text )
	{
		HostNotices.SendAll( "hill", text, 4f );
		TextToSpeech.Say( "hill", text, WorldPosition, volume: 0.8f );
	}
}
