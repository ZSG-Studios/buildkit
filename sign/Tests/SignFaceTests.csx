/// <summary>
/// The panels a screen draws with: one face, two back to back when two sided, or one that turns
/// to the viewer. Removing the view removes them.
/// </summary>
public static class SignFaceTests
{
	public static string Run()
	{
		var check = new SignCheck();
		var camera = Game.ActiveScene.Camera;
		check.True( camera.IsValid(), "there is a camera" );
		if ( !camera.IsValid() ) return check.Result();

		var holder = new GameObject( true, "sign_test_faces" );
		var pose = new Transform( camera.WorldPosition + camera.WorldRotation.Forward * 200f, Rotation.LookAt( -camera.WorldRotation.Forward ) );
		var view = new SignView();

		try
		{
			var design = SignFixture.Design( "Faces" );
			Draw( view, holder, pose, design );
			var faces = Faces( holder );
			check.Equal( 1, faces.Count, "one face" );

			design.TwoSided = true;
			Draw( view, holder, pose, design );
			faces = Faces( holder );
			check.Equal( 2, faces.Count, "two sided" );
			if ( faces.Count == 2 )
			{
				check.True( faces[0].WorldRotation.Forward.Dot( faces[1].WorldRotation.Forward ) < -0.99f, "back to back" );
				check.Equal( 1f, Seen( faces[0] ), "the front is drawn" );
				check.Equal( 0f, Seen( faces[1] ), "the back is not drawn through it" );
			}

			design.FaceViewer = true;
			Draw( view, holder, pose, design );
			faces = Faces( holder );
			check.Equal( 1, faces.Count, "facing the viewer needs one face" );
			if ( faces.Count == 1 )
				check.True( faces[0].GetComponent<Sandbox.WorldPanel>().Billboard == TextRenderer.BillboardMode.YOnly, "that turns about the vertical" );

			view.Close();
			check.Equal( 0, Faces( holder ).Count, "closed" );
		}
		finally
		{
			view.Close();
			SignFixture.Destroy( holder );
		}
		return check.Result();
	}

	static void Draw( SignView view, GameObject parent, Transform pose, SignDesign design )
		=> view.Draw( parent, pose, design, design.Write(), null, Color.White );

	static float Seen( GameObject face ) => face.GetComponent<Sandbox.WorldPanel>().GetPanel().Style.Opacity ?? 1f;

	// Destroy takes effect at the end of the frame, so faces on their way out don't count.
	static List<GameObject> Faces( GameObject parent )
		=> parent.Children.Where( child => child.Name == "sign_face" && !child.IsDestroyed ).ToList();
}
