/// <summary>
/// The owner copy of the constructs survives encoding: kinds, sources, anchors, pending clicks, and a
/// world fallback when the client can't find the anchor.
/// </summary>
public static class AlignCodecTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		try
		{
			var box = scene.Box( new Vector3( 0, 50, 0 ), Rotation.FromYaw( 30 ) );
			var set = new AlignConstructSet();
			set.Add( AlignConstruct.Create( AlignConstructKind.Line, AlignPickMode.LineHitNormal, box, new Vector3( 3, 52, 1 ), Vector3.Up ) );
			AlignTestScene.Add( set, AlignConstructKind.Plane, new Vector3( -1.25f, 1e-5f, 7 ), Vector3.Left );
			set.AddPending( AlignPickMode.PlaneThreePoints, AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.PlaneThreePoints, null, new Vector3( 9, 9, 9 ), Vector3.Zero ) );

			var data = AlignConstructCodec.Encode( set );

			// A client that can see the box.
			var copy = new AlignConstructSet();
			AlignConstructCodec.Decode( data, ( Guid id ) => id == box.Id ? box : null, copy );
			check.Equal( 2, copy.Count, "two constructs" );
			check.Equal( 1, copy.Pending.Count, "one pending click" );
			check.Equal( AlignPickMode.PlaneThreePoints, copy.PendingMode, "pending mode" );

			var line = copy.Items[0];
			check.Equal( AlignConstructKind.Line, line.Kind, "line kind" );
			check.Equal( AlignPickMode.LineHitNormal, line.Source, "line source" );
			check.True( line.Anchored && line.Anchor == box, "line anchored to the box" );
			check.Near( set.Items[0].LocalOrigin, line.LocalOrigin, 0.0001f, "local origin exact" );
			check.Near( Vector3.Up, line.WorldDirection(), 0.0001f, "direction" );

			var plane = copy.Items[1];
			check.True( !plane.Anchored, "plane fixed in the world" );
			check.Near( new Vector3( -1.25f, 1e-5f, 7 ), plane.WorldOrigin(), 0.000001f, "numbers round-trip exactly" );
			check.Near( Vector3.Left, plane.WorldDirection(), 0.0001f, "plane normal" );
			check.Near( new Vector3( 9, 9, 9 ), copy.Pending[0].WorldOrigin(), 0.0001f, "pending click" );

			// A client that can't see the box draws the line where it was.
			var blind = new AlignConstructSet();
			AlignConstructCodec.Decode( data, ( Guid id ) => null, blind );
			check.True( !blind.Items[0].Anchored, "no anchor found, so fixed in the world" );
			check.Near( new Vector3( 3, 52, 1 ), blind.Items[0].WorldOrigin(), 0.001f, "world snapshot used" );

			// Junk is skipped, empty input empties the set.
			var junk = new AlignConstructSet();
			AlignConstructCodec.Decode( data + "\nI;x;y\nnot a line", ( Guid id ) => box, junk );
			check.Equal( 2, junk.Count, "bad lines skipped" );
			AlignConstructCodec.Decode( "", ( Guid id ) => null, junk );
			check.Equal( 0, junk.Count, "empty data empties the set" );
			AlignConstructCodec.Decode( null, ( Guid id ) => null, junk );
			check.Equal( 0, junk.Count, "null data is fine" );
			check.Equal( "", AlignConstructCodec.Encode( null ), "null set encodes to nothing" );

			// A copy never holds more than the codec's caps, however many lines arrive.
			var many = new AlignConstructSet();
			for ( int i = 0; i < AlignConstructCodec.MaxItems + 20; i++ )
				AlignTestScene.Add( many, AlignConstructKind.Point, new Vector3( i, 0, 0 ), Vector3.Zero );
			for ( int i = 0; i < AlignConstructCodec.MaxPending + 3; i++ )
				many.AddPending( AlignPickMode.PlaneThreePoints, AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.PlaneThreePoints, null, new Vector3( 0, i, 0 ), Vector3.Zero ) );
			var capped = new AlignConstructSet();
			check.True( AlignConstructCodec.Decode( AlignConstructCodec.Encode( many ), ( Guid id ) => null, capped ), "a long list decodes" );
			check.Equal( AlignConstructCodec.MaxItems, capped.Count, "items stop at MaxItems" );
			check.Equal( AlignConstructCodec.MaxPending, capped.Pending.Count, "pending clicks stop at MaxPending" );
			check.Near( new Vector3( AlignConstructCodec.MaxItems - 1, 0, 0 ), capped.Items[capped.Count - 1].WorldOrigin(), 0.0001f, "the first MaxItems are kept, in order" );

			// Data longer than MaxLength is ignored without being read, and the copy stays as it was.
			var huge = "0\n" + new string( 'x', AlignConstructCodec.MaxLength );
			check.True( !AlignConstructCodec.Decode( huge, ( Guid id ) => null, capped ), "oversized data is refused" );
			check.Equal( AlignConstructCodec.MaxItems, capped.Count, "and leaves the copy alone" );
			check.True( AlignConstructCodec.Encode( capped ).Length <= AlignConstructCodec.MaxLength, "a full list fits in MaxLength" );
		}
		finally
		{
			scene.Clean();
		}

		return check.Result();
	}
}
