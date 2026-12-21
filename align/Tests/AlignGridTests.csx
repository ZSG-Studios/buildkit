/// <summary>XYZ offset grid behavior without activating the tool or reading presets.</summary>
public static class AlignGridTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var holder = new GameObject( false, "align_test_offset_grid" );
		try
		{
			var tool = holder.AddComponent<AlignTool>( false );
			check.Equal( false, tool.GridLock, "grid lock starts disabled" );
			check.Equal( 8f, tool.MoveGrid, "default move grid" );
			check.Equal( 15f, tool.TurnGrid, "default turn grid" );
			tool.GridSize = 32f;
			tool.GridAngle = 45f;

			var freeMove = new Vector3( 0.125f, -3.375f, 27.625f );
			var freeTurn = new Angles( -0.25f, 17.125f, -22.625f );
			Set( check, tool, freeMove, freeTurn, freeMove, freeTurn, "unlocked precision" );

			tool.GridLock = true;
			Set( check, tool, new Vector3( 4f, -4f, 11.9f ), new Angles( -7.5f, 7.5f, -22.5f ),
				new Vector3( 8f, -8f, 8f ), new Angles( -15f, 15f, -30f ), "nearest and signed half steps" );

			tool.MoveGrid = 4f;
			tool.TurnGrid = 30f;
			Set( check, tool, new Vector3( 2f, -6f, 0f ), new Angles( 15f, -45f, 0f ),
				new Vector3( 4f, -8f, 0f ), new Angles( 30f, -60f, 0f ), "independent custom grids" );
			tool.NormalizeOffsets();
			Expect( check, tool, new Vector3( 4f, -8f, 0f ), new Angles( 30f, -60f, 0f ), "repeat normalization" );

			Set( check, tool, new Vector3( -1.75f, 1.75f, 0f ), new Angles( -14.75f, 0f, 14.75f ),
				Vector3.Zero, new Angles(), "zero and offsets just below half a step" );

			Set( check, tool, new Vector3( 5000f, -5000f, -4095f ), new Angles( 500f, -500f, 358f ),
				new Vector3( 512f, -512f, -512f ), new Angles( 180f, -180f, 180f ), "locked displacement and turn limits" );

			tool.MoveGrid = 10f;
			tool.TurnGrid = 14f;
			Set( check, tool, new Vector3( 5000f, -5000f, 0f ), new Angles( 500f, -500f, 0f ),
				new Vector3( 510f, -510f, 0f ), new Angles( 168f, -168f, 0f ), "nearest legal multiple at non-divisible limits" );

			tool.MoveGrid = 4096f;
			tool.TurnGrid = 360f;
			Set( check, tool, new Vector3( 16, -16, 48 ), new Angles( -45, 45, 135 ),
				new Vector3( 32, -32, 64 ), new Angles( -90, 90, 180 ), "legacy steps use bounded grids" );
			check.Equal( 32f, tool.MoveGrid, "move grid cap" );
			check.Equal( 90f, tool.TurnGrid, "turn grid cap" );

			tool.MoveGrid = 0f;
			tool.TurnGrid = float.NaN;
			Set( check, tool, new Vector3( 4f, -4f, 0f ), new Angles( 7.5f, -7.5f, 0f ),
				new Vector3( 8f, -8f, 0f ), new Angles( 15f, -15f, 0f ), "invalid preset steps use the defaults" );

			tool.GridLock = false;
			Set( check, tool, new Vector3( 5000f, -5000f, -511.75f ), new Angles( 500f, -500f, 178.25f ),
				new Vector3( 512f, -512f, -511.75f ), new Angles( 180f, -180f, 178.25f ), "unlocked limits preserve legal fractions" );
			Set( check, tool, new Vector3( float.NaN, -3.375f, float.PositiveInfinity ),
				new Angles( float.NegativeInfinity, 17.125f, float.NaN ), new Vector3( 0f, -3.375f, 0f ),
				new Angles( 0f, 17.125f, 0f ), "non-finite axes normalize separately" );

			check.Equal( 32f, tool.GridSize, "offset move grid leaves the separate Snap action size unchanged" );
			check.Equal( 45f, tool.GridAngle, "offset turn grid leaves the separate Snap action angle unchanged" );
		}
		finally { holder.Destroy(); }
		return check.Result();
	}

	static void Set( AlignCheck check, AlignTool tool, Vector3 offset, Angles turn, Vector3 expectedOffset,
		Angles expectedTurn, string name )
	{
		tool.OffsetPosition = offset;
		tool.OffsetAngles = turn;
		tool.NormalizeOffsets();
		Expect( check, tool, expectedOffset, expectedTurn, name );
	}

	static void Expect( AlignCheck check, AlignTool tool, Vector3 offset, Angles turn, string name )
	{
		check.Equal( offset.x, tool.OffsetPosition.x, name + " X" );
		check.Equal( offset.y, tool.OffsetPosition.y, name + " Y" );
		check.Equal( offset.z, tool.OffsetPosition.z, name + " Z" );
		check.Equal( turn.pitch, tool.OffsetAngles.pitch, name + " pitch" );
		check.Equal( turn.yaw, tool.OffsetAngles.yaw, name + " yaw" );
		check.Equal( turn.roll, tool.OffsetAngles.roll, name + " roll" );
	}
}
