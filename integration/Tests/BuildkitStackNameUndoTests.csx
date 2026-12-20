// Disposable integration harness only. Exercise two Stack generations and two
// Blueprint pastes. Dispatch only the captured holders, never player history.
public static class BuildkitStackNameUndoTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -10 );
		var tokens = new List<GameObject>();
		try
		{
			const string label = "[Storage] Beam";
			const string old = "[76561198000000001] [76561198000000002] [Storage] Beam";
			var id = rig.Caller.SteamId.ToString();
			var expected = (id.Length == 17 ? "[" + id + "] " : "") + label;
			var source = rig.Prop( Vector3.Zero, old );
			var stack = new List<GameObject> { source };
			for ( int i = 0; i < 2; i++ )
			{
				var from = stack[i];
				var request = new StackRequest { Count = 1, Weld = StackWeld.Chain, Freeze = true };
				var job = new StackJob( rig.Caller, from, request, StackServerHost.Placements( from, request ), null );
				job.Step( 1 );
				rig.Track( job.Copies() );
				check.Equal( 1, job.Copies().Count, "Stack generation " + i );
				if ( job.Copies().Count != 1 ) return check.Result();
				stack.Add( job.Copies()[0] );
				check.True( Named( stack[i + 1], rig, expected ), "new copy has one current prefix and the custom label" );
				check.True( Named( from, rig, i == 0 ? old : expected ), "stacking preserves the input root" );
			}

			var first = Paste( rig, check, stack[2], 500f, tokens );
			if ( first.Count != 3 || tokens.Count != 1 ) return check.Result();
			check.True( first.All( x => !stack.Contains( x ) && Named( x, rig, expected ) ), "first paste has separate owned roots" );
			var second = Paste( rig, check, first[0], 1000f, tokens );
			if ( second.Count != 3 || tokens.Count != 2 ) return check.Result();
			check.True( second.All( x => !stack.Contains( x ) && !first.Contains( x ) && Named( x, rig, expected ) ), "second paste has separate owned roots" );
			check.True( tokens[0] != tokens[1], "distinct undo holders despite identical labels" );
			Undo( check, tokens[1], second );
			check.True( first.All( x => Named( x, rig, expected ) ), "first paste still owned and named after second undo" );
			Undo( check, tokens[0], first );
			check.True( stack.Skip( 1 ).All( x => Named( x, rig, expected ) ), "both Stack generations survive both undos" );
			check.True( Named( source, rig, old ), "original retains its exact label and actual owner" );
		}
		finally
		{
			foreach ( var token in tokens )
				if ( token.IsValid() && !token.IsDestroyed ) token.DestroyImmediate();
			rig.Clean();
		}
		return check.Result();
	}

	static bool Named( GameObject go, BuildkitRig rig, string expected ) =>
		go.IsValid() && !go.IsDestroyed && !BlueprintRemoval.IsPending( go ) &&
		go.Name == expected && go.GetComponent<Ownable>( true )?.Owner == rig.Caller;

	static List<GameObject> Paste( BuildkitRig rig, BuildkitCheck check, GameObject from, float height, List<GameObject> tokens )
	{
		var before = tokens.Count;
		var text = rig.Copy( from );
		check.True( text is not null && rig.LastCount == 3, "connected copy " + before + " " + rig.LastReason );
		if ( text is null || rig.LastCount != 3 ) return new List<GameObject>();
		var result = BlueprintHost.Hooks().Paste( new BlueprintPasteRequest
		{
			Caller = rig.Caller, Player = rig.Player, Point = rig.Base + Vector3.Up * height,
			Frozen = true, KeepConstraints = true,
			OnUndo = ( GameObject holder ) => { tokens.Add( holder ); return true; }
		} );
		var job = BlueprintCallers.For( rig.Caller )?.Job;
		check.True( !result.Refused && job is not null, "paste " + before + " " + result.Reason );
		if ( result.Refused || job is null ) return new List<GameObject>();
		job.RunToEnd();
		var roots = job.Roots.ToList();
		rig.Track( roots );
		check.Equal( 3, roots.Count, "paste root count" );
		check.Equal( before + 1, tokens.Count, "one token per paste" );
		return roots;
	}

	static void Undo( BuildkitCheck check, GameObject token, List<GameObject> roots )
	{
		var bundle = BlueprintUndoBundle.Find( token );
		var exact = bundle.IsValid() && bundle.OwnerId == Connection.Local.Id && bundle.Members.Count == 3 &&
			roots.All( x => bundle.Members.Contains( x ) );
		check.True( exact, "bundle holds this generation by identity" );
		if ( !exact ) return;
		check.Equal( 1, BlueprintUndoBundle.Undone( new UndoEvent { Objects = new List<GameObject> { token } } ), "one targeted undo" );
		check.True( bundle.IsRemoved && roots.All( x => !x.IsValid() || x.IsDestroyed ), "small paste scheduled for destruction" );
		token.DestroyImmediate();
		check.True( BlueprintUndoBundle.Find( token ) is null, "holder unindexed" );
	}
}
