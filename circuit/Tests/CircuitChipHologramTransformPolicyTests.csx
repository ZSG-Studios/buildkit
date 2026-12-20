/// <summary>Checks that neutral and reused transforms respect a sub-unit hologram scale cap.</summary>
public static class CircuitChipHologramTransformPolicyTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		var savedCap = policy.MaxHologramScale;
		CircuitChipHolograms holograms = null;
		try
		{
			var origin = new Vector3( -2000, -2500, 2400 );
			var chip = rig.Chip( "@persist N", origin );
			holograms = CircuitChipTestRig.Runtime( chip )?.Holograms;
			check.True( holograms is not null, "chip runtime started" );
			if ( holograms is null ) return check.Result();

			policy.MaxHologramScale = 0.5f;
			var owner = holograms.OwnerId;
			var before = CircuitChipSystem.HologramsOf( owner );
			var neutral = holograms.Create( 1, origin, Vector3.One, new Angles( 0, 0, 0 ), Color.White, "cube" );
			check.True( neutral.IsValid(), "neutral request creates a hologram" );
			if ( !neutral.IsValid() ) return check.Result();
			check.Near( origin, neutral.WorldPosition, 0.01f, "neutral request stays at the chip centre" );
			check.Near( Rotation.Identity.Forward, neutral.WorldRotation.Forward, 0.001f, "neutral rotation faces forward" );
			check.Near( Rotation.Identity.Up, neutral.WorldRotation.Up, 0.001f, "neutral rotation stays upright" );
			check.Near( new Vector3( 0.5f ), neutral.WorldScale, 0.001f, "a unit request is still clamped below one" );
			check.Equal( before + 1, CircuitChipSystem.HologramsOf( owner ), "new slot charges once" );

			var offset = origin + Vector3.Up * 25f;
			var angles = new Angles( 0, 45, 0 );
			var scale = new Vector3( 0.25f, 2f, 0.375f );
			var reused = holograms.Create( 1, offset, scale, angles, Color.White, "cube" );
			check.True( reused == neutral && holograms.Get( 1 ) == neutral, "reusing the slot retains its object" );
			check.Near( offset, neutral.WorldPosition, 0.01f, "reuse applies non-neutral position" );
			check.Near( angles.ToRotation().Forward, neutral.WorldRotation.Forward, 0.001f, "reuse applies non-neutral rotation" );
			check.Near( new Vector3( 0.25f, 0.5f, 0.375f ), neutral.WorldScale, 0.001f, "reuse clamps only the out-of-range axis" );
			check.Equal( 1, holograms.Count, "reuse preserves the slot count" );
			check.Equal( before + 1, CircuitChipSystem.HologramsOf( owner ), "reuse adds no owner charge" );
			holograms.Clear();
			check.Equal( before, CircuitChipSystem.HologramsOf( owner ), "clearing the fixture restores the owner count" );
		}
		finally
		{
			policy.MaxHologramScale = savedCap;
			holograms?.Clear();
			rig.Dispose();
		}

		return check.Result();
	}
}
