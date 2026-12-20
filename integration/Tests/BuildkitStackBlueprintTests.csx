/// <summary>
/// Stack makes welded, no-collided copies of a prop; Blueprint then copies the stack from its original
/// and pastes it. Every weld and no-collide comes back between the pasted props (never the originals),
/// switched on, owned by the paster, with the stack's layout kept. A chain stack needs no no-collide
/// object (its welds already keep the pairs apart), so an original-weld stack with no-collide carries
/// the filter-survival coverage. A stack joined only by no-collides is still copied whole.
/// </summary>
public static class BuildkitStackBlueprintTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -10 );
		try
		{
			var source = rig.Prop( Vector3.Zero, "bk_stack_source" );
			var request = new StackRequest { Count = 3, Weld = StackWeld.Chain, NoCollide = true, Freeze = true };
			var copies = Stack( rig, source, request );
			check.Equal( 3, copies.Count, "Stack placed three copies" );
			var steamId = rig.Caller.SteamId.ToString();
			var expected = (steamId.Length == 17 ? "[" + steamId + "] " : "") + "bk_stack_source";
			check.True( copies.All( x => x.Name == expected ), "Stack names each copy once for its owner" );
			check.Equal( "bk_stack_source", source.Name, "Stack leaves its source alone" );
			var stack = new List<GameObject> { source };
			stack.AddRange( copies );
			check.Equal( 3, Welds( stack ).Count, "three chain welds" );
			check.Equal( 0, Filters( stack ).Count, "a chain stack makes no no-collide object (the welds already keep the pairs apart)" );

			var text = rig.Copy( source );
			check.True( text is not null, "Blueprint copies the stack: " + rig.LastReason );
			check.Equal( 4, rig.LastCount, "the original and its three copies, through the welds" );
			if ( text is null ) return check.Result();

			var roots = rig.Paste( new Vector3( 0f, 0f, 600f ) );
			check.Equal( 4, roots.Count, "the paste brings four props: " + rig.LastReason );
			check.True( roots.All( x => !stack.Contains( x ) ), "the pasted props are new" );

			check.True( roots.All( x => x.Name == expected ), "pasting stacked copies keeps just one owner prefix" );
			var welds = Welds( roots );
			check.Equal( 3, welds.Count, "every weld survives" );
			foreach ( var weld in welds )
			{
				check.True( weld.Body.IsValid() && roots.Contains( weld.Body.Root ), "a pasted weld joins two pasted props" );
				check.True( weld.Body.IsValid() && !stack.Contains( weld.Body.Root ), "never an original" );
				check.True( weld.GameObject.Enabled && weld.Enabled, "the pasted weld is switched on" );
				check.Near( 0f, weld.LinearFrequency, 0.001f, "the pasted weld stays rigid" );
				check.True( !weld.EnableCollision, "the weld keeps the stack's no-collide setting" );
				check.True( weld.GameObject.Components.Get<Ownable>( FindMode.EverythingInSelf )?.Owner == rig.Caller, "the pasted weld is the paster's" );
			}

			var filters = Filters( roots );
			check.Equal( 0, filters.Count, "the pasted chain stack brings no no-collide object" );

			// Filter survival: an original-weld stack with no-collide keeps one filter per copy, and the
			// paste brings every weld and filter back switched on, between the pasted props.
			var wsource = rig.Prop( new Vector3( -300f, 0f, 0f ), "bk_stack_welded" );
			var wcopies = Stack( rig, wsource, new StackRequest { Count = 3, Weld = StackWeld.Original, NoCollide = true, Freeze = true } );
			check.Equal( 3, wcopies.Count, "the welded stack placed three copies" );
			var wstack = new List<GameObject> { wsource };
			wstack.AddRange( wcopies );
			check.Equal( 3, Welds( wstack ).Count, "three welds to the original" );
			check.Equal( 3, Filters( wstack ).Count, "one no-collide filter per copy" );

			var wtext = rig.Copy( wsource );
			check.True( wtext is not null, "Blueprint copies the welded stack: " + rig.LastReason );
			check.Equal( 4, rig.LastCount, "the welded stack's original and its three copies, through the welds" );
			if ( wtext is null ) return check.Result();

			var wroots = rig.Paste( new Vector3( -300f, 0f, 600f ) );
			check.Equal( 4, wroots.Count, "the paste brings four props: " + rig.LastReason );
			check.True( wroots.All( x => !wstack.Contains( x ) ), "the pasted welded props are new" );

			var wwelds = Welds( wroots );
			check.Equal( 3, wwelds.Count, "every weld survives" );
			foreach ( var weld in wwelds )
			{
				check.True( weld.Body.IsValid() && wroots.Contains( weld.Body.Root ) && !wstack.Contains( weld.Body.Root ), "a pasted weld joins two pasted props" );
				check.True( weld.GameObject.Enabled && weld.Enabled, "the pasted weld is switched on" );
				check.True( weld.GameObject.Components.Get<Ownable>( FindMode.EverythingInSelf )?.Owner == rig.Caller, "the pasted weld is the paster's" );
			}

			var wfilters = Filters( wroots );
			check.Equal( 3, wfilters.Count, "every no-collide survives" );
			foreach ( var filter in wfilters )
			{
				check.True( filter.Body.IsValid() && wroots.Contains( filter.Body.Root ) && !wstack.Contains( filter.Body.Root ), "a pasted no-collide pairs two pasted props" );
				check.True( filter.GameObject.Root != filter.Body.Root, "between two different props" );
			}

			// The layout comes along: each pasted prop sits where its original sat, shifted by one offset.
			// Each copy owns a weld to its predecessor. Only the source has no outgoing weld.
			var sources = roots.Where( x => !welds.Any( joint => joint.GameObject.Root == x ) ).ToList();
			check.Equal( 1, sources.Count, "one pasted source regardless of root order" );
			var shift = sources.FirstOrDefault()?.WorldPosition - source.WorldPosition;
			check.True( shift is not null, "the pasted original is there" );
			if ( shift is { } by )
			{
				foreach ( var original in stack )
				{
					check.True( roots.Any( x => x.WorldPosition.Distance( original.WorldPosition + by ) < 0.1f ), "a pasted prop sits where its original sat: " + original.Name );
				}
			}

			check.True( Welds( stack ).All( x => stack.Contains( x.Body.Root ) ), "the original welds still join the originals" );

			// A stack held together only by no-collides is still one contraption to Blueprint.
			var loose = rig.Prop( new Vector3( 300f, 0f, 0f ), "bk_stack_loose" );
			var looseCopies = Stack( rig, loose, new StackRequest { Count = 2, NoCollide = true, Freeze = true } );
			check.Equal( 2, looseCopies.Count, "Stack placed two no-collided copies" );
			check.True( rig.Copy( loose ) is not null, "Blueprint copies the no-collided stack: " + rig.LastReason );
			check.Equal( 3, rig.LastCount, "the original and both copies, through the no-collides" );
			var looseRoots = rig.Paste( new Vector3( 300f, 0f, 600f ) );
			check.Equal( 3, looseRoots.Count, "the paste brings three props" );
			check.Equal( 2, Filters( looseRoots ).Count( x => looseRoots.Contains( x.Body?.Root ) ), "both no-collides pair pasted props" );
		}
		finally
		{
			rig.Clean();
		}

		return check.Result();
	}

	// Runs a stack of the source to the end, as the host's queue does, owned by the caller.
	static List<GameObject> Stack( BuildkitRig rig, GameObject source, StackRequest request )
	{
		var job = new StackJob( rig.Caller, source, request, StackServerHost.Placements( source, request ), null );
		for ( var i = 0; i < 100 && !job.Done; i++ ) job.Step( 10 );
		var copies = job.Copies().ToList();
		rig.Track( copies );
		return copies;
	}

	static List<FixedJoint> Welds( IEnumerable<GameObject> roots ) => roots.SelectMany( x => x.Components.GetAll<FixedJoint>( FindMode.EverythingInSelfAndDescendants ) ).ToList();

	static List<PhysicsFilter> Filters( IEnumerable<GameObject> roots ) => roots.SelectMany( x => x.Components.GetAll<PhysicsFilter>( FindMode.EverythingInSelfAndDescendants ) ).ToList();
}
