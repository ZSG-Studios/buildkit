/// <summary>
/// Undoing a change's marker puts back the look from before it, step by step, unless someone has
/// changed it since, the player may no longer, or it would pass the limit.
/// </summary>
public static class SurfaceUndoTests
{
	public static string Run()
	{
		var check = new SurfaceCheck();
		var prop = SurfaceFixture.Prop();
		var other = SurfaceFixture.Prop();
		var guard = SurfaceBuildGuard.Current();
		try
		{
			SurfaceFixture.Reset();
			var first = SurfaceFixture.Request( prop, SurfaceFixture.Red() );
			SurfaceServerHost.Apply( first );
			var red = SurfaceServerHost.Look( prop );
			var second = SurfaceFixture.Request( prop, new SurfaceSettings { Brightness = 2f } );
			SurfaceServerHost.Apply( second );

			SurfaceUndo.Undone( new UndoEvent { Objects = new List<GameObject> { second.Undo } } );
			check.Equal( red, SurfaceServerHost.Look( prop ), "back to the first change" );
			SurfaceUndo.Undone( new UndoEvent { Objects = new List<GameObject> { first.Undo } } );
			check.Equal( "", SurfaceServerHost.Look( prop ), "back to the original" );
			check.True( prop.GetComponent<SurfaceState>().Shown( prop.GetComponent<ModelRenderer>(), 0 ) is null, "original material" );

			var mine = SurfaceFixture.Request( prop, SurfaceFixture.Red() );
			SurfaceServerHost.Apply( mine );
			SurfaceServerHost.Apply( SurfaceFixture.Request( prop, new SurfaceSettings { Brightness = 3f } ) );
			var newer = SurfaceServerHost.Look( prop );
			SurfaceUndo.Undone( new UndoEvent { Objects = new List<GameObject> { mine.Undo } } );
			check.Equal( newer, SurfaceServerHost.Look( prop ), "a later change is not wiped" );

			SurfaceServerHost.Reset( SurfaceFixture.Request( prop, null ) );
			var again = SurfaceFixture.Request( prop, SurfaceFixture.Red() );
			SurfaceServerHost.Apply( again );
			SurfaceBuildGuard.Install( ( caller, target, remove ) => false );
			SurfaceUndo.Undone( new UndoEvent { Objects = new List<GameObject> { again.Undo } } );
			check.True( SurfaceServerHost.Look( prop ) != "", "no undo once the player may not change it" );
			SurfaceBuildGuard.Install( guard );

			SurfaceServerHost.Policy().MaxEditedPerPlayer = 1;
			var restore = SurfaceFixture.Request( prop, null );
			SurfaceServerHost.Reset( restore );
			check.True( SurfaceServerHost.Apply( SurfaceFixture.Request( other, SurfaceFixture.Red() ) ) is null, "the freed place is used" );
			SurfaceUndo.Undone( new UndoEvent { Objects = new List<GameObject> { restore.Undo } } );
			check.Equal( "", SurfaceServerHost.Look( prop ), "undoing a restore keeps to the limit" );
			check.Equal( 1, SurfaceServerHost.Edited( Connection.Local ), "one prop counted" );

			SurfaceServerHost.Policy().MaxEditedPerPlayer = 0;
			var oldest = SurfaceFixture.Request( other, new SurfaceSettings { Brightness = 1.5f } );
			SurfaceServerHost.Apply( oldest );
			for ( var i = 0; i < SurfaceUndo.MaxPerPlayer; i++ )
				SurfaceServerHost.Apply( SurfaceFixture.Request( other, new SurfaceSettings { Brightness = i % 2 == 0 ? 2f : 2.5f } ) );
			check.Equal( SurfaceUndo.MaxPerPlayer, SurfaceUndo.Count( Connection.Local ), "undo markers are capped" );
			check.True( !oldest.Undo.IsValid(), "the oldest marker is destroyed" );

			other.DestroyImmediate();
			SurfaceServerHost.Apply( SurfaceFixture.Request( prop, new SurfaceSettings { Brightness = 3f } ) );
			check.True( SurfaceUndo.Count( Connection.Local ) < SurfaceUndo.MaxPerPlayer, "markers of a removed prop are dropped" );
		}
		finally
		{
			SurfaceBuildGuard.Install( guard );
			SurfaceServerHost.Policy().Reset();
			SurfaceFixture.Destroy( prop );
			SurfaceFixture.Destroy( other );
		}
		return check.Result();
	}
}
