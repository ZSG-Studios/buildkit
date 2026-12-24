using Buildkit.Extender;

/// <summary>
/// Works out the positions of a ring of boxes in a job on a later frame, then builds them.
/// </summary>
public static class RingBuilder
{
	public const int MaxBoxes = 300;

	private static readonly List<GameObject> made = new List<GameObject>();

	public static void Command( Connection caller, string[] words )
	{
		var player = Player.FindForConnection( caller );
		if ( !player.IsValid() ) return;

		var count = 40;
		if ( words.Length > 0 && !int.TryParse( words[0], out count ) ) count = 40;
		count = count.Clamp( 1, MaxBoxes );

		var centre = player.WorldPosition;

		// Only the newest ring matters.
		Jobs.Cancel( "ring" );

		// The work only does sums. It runs in one piece; split anything long with Jobs.Map or Jobs.Steps.
		var job = Jobs.Run( "ring", count, ( boxes, token ) =>
		{
			var points = new List<Vector3>();
			var radius = 100f + boxes * 2f;

			for ( var i = 0; i < boxes && !token.Cancelled; i++ )
			{
				var angle = i / (float)boxes * System.MathF.PI * 2f;
				points.Add( new Vector3( System.MathF.Cos( angle ) * radius, System.MathF.Sin( angle ) * radius, 20f ) );
			}

			return points;
		}, points => Spawn( centre, points ) );

		if ( job.State == JobState.Refused ) HostNotices.Send( "ring", caller, job.Error );
	}

	// Called once the work is done.
	private static void Spawn( Vector3 centre, List<Vector3> points )
	{
		foreach ( var old in made )
		{
			if ( old.IsValid() ) old.Destroy();
		}

		made.Clear();

		foreach ( var point in points )
		{
			var go = new GameObject( true, "ring box" );
			go.WorldPosition = centre + point;
			go.WorldScale = 0.3f;
			go.AddComponent<ModelRenderer>().Model = Model.Load( "models/dev/box.vmdl" );
			go.NetworkSpawn();
			made.Add( go );
		}
	}
}
