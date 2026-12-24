/// <summary>
/// Many animated signs: no more than the draw budget get panels, animated ones take turns, and one
/// pass over all of them stays cheap. The time is logged.
/// </summary>
public static class SignScaleTests
{
	const int Signs = 200;

	public static string Run()
	{
		var check = new SignCheck();
		var camera = Game.ActiveScene.Camera;
		check.True( camera.IsValid(), "there is a camera" );
		if ( !camera.IsValid() ) return check.Result();

		var design = SignFixture.Design( "{players} {time}" );
		design.Lines[0].Effect = SignEffect.Rainbow;
		design.Lines.Add( new SignLine { Text = "scrolling news", Effect = SignEffect.Scroll } );
		design.Lines.Add( new SignLine { Text = "pulse", Effect = SignEffect.Pulse } );
		var key = design.Write();
		var signs = new List<GameObject>();
		var views = new List<SignView>();
		SignDrawBudget.Clear();

		try
		{
			var start = camera.WorldPosition + camera.WorldRotation.Forward * 200f;
			for ( var i = 0; i < Signs; i++ )
			{
				signs.Add( SignServerHost.Spawn( Connection.Local, design, new Transform( start + Vector3.Up * i * 2f ), null ) );
				views.Add( new SignView() );
			}

			var timer = System.Diagnostics.Stopwatch.StartNew();
			for ( var i = 0; i < Signs; i++ )
				views[i].Draw( signs[i], signs[i].WorldTransform, design, key, signs[i].GetComponent<SignScreen>(), null );
			var opening = timer.Elapsed.TotalMilliseconds;

			check.True( SignDrawBudget.Count() <= SignDrawBudget.MaxDrawn, "drawn screens are capped: " + SignDrawBudget.Count() );

			timer.Restart();
			for ( var i = 0; i < Signs; i++ )
				views[i].Draw( signs[i], signs[i].WorldTransform, design, key, signs[i].GetComponent<SignScreen>(), null );
			var pass = timer.Elapsed.TotalMilliseconds;
			Log.Info( $"sign scale: opened {Signs} signs in {opening:0.0} ms, one pass {pass:0.00} ms" );

			var moving = 0;
			for ( var i = 0; i < Signs; i++ )
				if ( SignDrawBudget.Due( i, 7, Signs ) ) moving++;
			check.True( moving <= SignDrawBudget.MaxAnimatedPerFrame, "one frame animates at most the limit: " + moving );

			foreach ( var view in views ) view.Close();
			check.Equal( 0, SignDrawBudget.Count(), "closing releases the budget" );
		}
		finally
		{
			foreach ( var view in views ) view.Close();
			SignDrawBudget.Clear();
			foreach ( var sign in signs ) SignFixture.Destroy( sign );
		}
		return check.Result();
	}
}
