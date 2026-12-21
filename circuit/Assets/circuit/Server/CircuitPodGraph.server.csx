/// <summary>
/// Temporary index only during a native save or load containing an eligible occupied seat.
/// Count hidden and disabled producers even without ManualLink markers. Count every slot
/// on dynamic devices, including outputs absent from their current published port list.
/// </summary>
public sealed class CircuitPodGraph
{
	readonly Dictionary<Component, SignalConnection> rows = new();
	readonly Dictionary<Component, int> ends = new();
	bool complete;
	public string Refusal { get; private set; }
	int count;

	bool Reject( string why )
	{
		Refusal = why;
		return false;
	}

	public bool Sole( SignalConnection row )
	{
		if ( !complete ) return Reject( Refusal ?? "incomplete graph" );
		Refusal = null;
		if ( row is null || !row.Target.IsValid() ) return Reject( "missing light" );
		if ( !rows.TryGetValue( row.Target, out var sole ) ) return Reject( "unindexed light" );
		if ( sole is null ) return Reject( "multiple producers" );
		if ( sole != row ) return Reject( "different producer" );
		if ( !ends.TryGetValue( row.Target, out var stamped ) ) return Reject( "missing stamps" );
		if ( stamped != 2 ) return Reject( "stamp count " + stamped );
		return true;
	}

	public void Read( Scene scene )
	{
		complete = false;
		count = 0;
		Refusal = null;
		rows.Clear();
		ends.Clear();
		var current = "scene";
		try
		{
			foreach ( var go in scene.GetAllObjects( false ) )
			{
				if ( !go.IsValid() ) { Reject( "invalid object" ); return; }
				current = go.Name;
				// AfterLoad can still see old clothing marked for deletion. Inspect its
				// components like any other object so a pending producer still blocks.
				if ( ++count > 32768 ) { Reject( "object limit " + current ); return; }
				foreach ( var c in go.GetComponents<Component>( true ) )
				{
					if ( !c.IsValid() ) { Reject( "invalid component " + current ); return; }
					if ( ++count > 32768 ) { Reject( "component limit " + current ); return; }
					if ( !Visit( c ) ) { Reject( current + "/" + (Refusal ?? "unsupported component") ); return; }
				}
			}
			complete = true;
		}
		catch ( Exception e ) { Reject( current + "/" + e.Message ); }
	}
	bool Add( SignalOutput port )
	{
		if ( port?.Connections is null ) return Reject( "missing output rows" );
		foreach ( var row in port.Connections )
		{
			if ( ++count > 32768 ) return Reject( "connection limit" );
			if ( row is null || !row.Target.IsValid() ) return Reject( "broken connection" );
			if ( row.Target is not PointLightEntity ) continue;
			if ( rows.ContainsKey( row.Target ) ) rows[row.Target] = null;
			else rows[row.Target] = row;
		}
		return true;
	}

	bool Visit( Component c )
	{
		if ( c is ManualLink link )
		{
			if ( link.SignalTarget is PointLightEntity light )
			{
				ends.TryGetValue( light, out var n );
				ends[light] = n + 1;
			}
			return true;
		}
		if ( c is SeatSignals seat ) return Add( seat.Entered ) && Add( seat.Exited ) && Add( seat.Occupied );
		if ( c is ButtonEntity button ) return Add( button.Pressed );
		if ( c is LengthConstraintEntity hydraulic ) return Add( hydraulic.Position );
		if ( c is MotorEntity motor ) return Add( motor.AngleOutput );
		if ( c is CircuitComponent part )
		{
			var entry = CircuitCatalog.Find( part.CatalogId );
			if ( entry is null || entry.IsExtension ) return Reject( "unknown catalog " + part.CatalogId );
			return Circuit( part );
		}
		return Passive( c );
	}

	bool Circuit( CircuitComponent c )
	{
		if ( c is CircuitChipComponent p0 ) return Add( p0.Out1 ) && Add( p0.Out2 ) && Add( p0.Out3 ) && Add( p0.Out4 ) && Add( p0.Out5 ) && Add( p0.Out6 ) && Add( p0.Out7 ) && Add( p0.Out8 );
		if ( c is CircuitButton p1 ) return Add( p1.Out );
		if ( c is CircuitConstant p2 ) return Add( p2.Out );
		if ( c is CircuitDataPlug p3 ) return Add( p3.Connected ) && Add( p3.OutA ) && Add( p3.OutB ) && Add( p3.OutC ) && Add( p3.OutD );
		if ( c is CircuitDataSocket p4 ) return Add( p4.Connected ) && Add( p4.OutA ) && Add( p4.OutB ) && Add( p4.OutC ) && Add( p4.OutD );
		if ( c is CircuitForcer p5 ) return Add( p5.Hit );
		if ( c is CircuitGps p6 ) return Add( p6.X ) && Add( p6.Y ) && Add( p6.Z ) && Add( p6.Pitch ) && Add( p6.Yaw ) && Add( p6.Roll ) && Add( p6.Speed );
		if ( c is CircuitGyroscope p7 ) return Add( p7.Pitch ) && Add( p7.Yaw ) && Add( p7.Roll );
		if ( c is CircuitHoverball p8 ) return Add( p8.TargetZ );
		if ( c is CircuitNumpadInput p9 ) return Add( p9.Out );
		if ( c is CircuitPodController p10 ) return Add( p10.Driving ) && Add( p10.Forward ) && Add( p10.Backward ) && Add( p10.Left ) && Add( p10.Right ) && Add( p10.Jump ) && Add( p10.Duck ) && Add( p10.Run ) && Add( p10.Walk ) && Add( p10.Attack1 ) && Add( p10.Attack2 ) && Add( p10.Reload ) && Add( p10.Use );
		if ( c is CircuitRanger p11 ) return Add( p11.Hit ) && Add( p11.Distance );
		if ( c is CircuitSpeedometer p12 ) return Add( p12.Speed );
		if ( c is CircuitTargetFinder p13 ) return Add( p13.Found ) && Add( p13.Distance ) && Add( p13.Count );
		if ( c is CircuitWeldLatch p14 ) return Add( p14.Welded );
		if ( c is CircuitWirelessRadio p15 ) return Add( p15.OutA ) && Add( p15.OutB ) && Add( p15.OutC ) && Add( p15.OutD );
		if ( c is CircuitAngleSplitGate p16 ) return Add( p16.Pitch ) && Add( p16.Yaw ) && Add( p16.Roll );
		if ( c is CircuitBinaryLogicGate p17 ) return Add( p17.Out );
		if ( c is CircuitBinaryNumberGate p18 ) return Add( p18.Out );
		if ( c is CircuitClampGate p19 ) return Add( p19.Out );
		if ( c is CircuitCompareGate p20 ) return Add( p20.Out );
		if ( c is CircuitCounterGate p21 ) return Add( p21.Count );
		if ( c is CircuitDelayGate p22 ) return Add( p22.Out );
		if ( c is CircuitIfGate p23 ) return Add( p23.Out );
		if ( c is CircuitLatchGate p24 ) return Add( p24.Out );
		if ( c is CircuitNotGate p25 ) return Add( p25.Out );
		if ( c is CircuitPulseGate p26 ) return Add( p26.Out );
		if ( c is CircuitSelectGate p27 ) return Add( p27.Out );
		if ( c is CircuitStringEqualGate p28 ) return Add( p28.Out );
		if ( c is CircuitStringFindGate p29 ) return Add( p29.Out );
		if ( c is CircuitStringLengthGate p30 ) return Add( p30.Out );
		if ( c is CircuitStringToNumberGate p31 ) return Add( p31.Out ) && Add( p31.Valid );
		if ( c is CircuitTimerGate p32 ) return Add( p32.Elapsed );
		if ( c is CircuitToggleGate p33 ) return Add( p33.Out );
		if ( c is CircuitUnaryNumberGate p34 ) return Add( p34.Out );
		if ( c is CircuitVectorLengthGate p35 ) return Add( p35.Out );
		if ( c is CircuitVectorMeasureGate p36 ) return Add( p36.Out );
		if ( c is CircuitVectorSplitGate p37 ) return Add( p37.X ) && Add( p37.Y ) && Add( p37.Z );
		foreach ( var port in c.Ports.Outputs )
			if ( port.Native ) return Reject( "unhandled port " + c.CatalogId + "/" + port.Id );
		return true;
	}

	// Scripting does not expose stock signal descriptors. Skip the common scenery
	// directly and check the exact serialized identity on other stock components.
	bool Passive( Component c )
	{
		if ( c is CircuitTickRunner || c is TextRenderer || c is SkinnedModelRenderer ||
			c is SpotLight || c is CapsuleCollider || c is LineRenderer || c is SpawnPoint ||
			c is Ownable || c is PointLightEntity || c is ModelRenderer || c is PointLight ||
			c is BoxCollider || c is ScreenPanel || c is Rigidbody || c is ModelCollider ||
			c is CameraComponent || c is Player || c is PlayerController ) return true;
		var type = c.Serialize()?["__type"]?.ToString();
		if ( type is not null && passive.Contains( type ) ) return true;
		Refusal = type ?? "unknown";
		return false;
	}

	static readonly HashSet<string> passive = new()
	{
		"CircuitLookPanels", "AlignTool", "BalloonTool", "BallSocketTool", "BlueprintTool",
		"BuilderTool", "BuildkitPlayMeter", "ButtonTool", "CameraFeed",
		"CameraTool", "CameraWeapon", "CircuitChipTool", "CircuitDoorTool",
		"CircuitGateTool", "CircuitMotionConfiguration", "CircuitSpawnTool", "CircuitWireTool",
		"ColourTool", "CrowbarWeapon", "DecalTool", "DefaultTonemapping",
		"DuplicatorTool", "ElasticTool", "EmitterTool", "EyePoser",
		"FacePoser", "FingerPoser", "HoverballTool", "HydraulicTool",
		"InflatorTool", "LightTool", "MaterialTool", "MotorTool",
		"MuscleTool", "NoclipMoveMode", "NoCollideTool", "PhygunViewmodel",
		"PhygunWorldmodel", "Physgun", "Player", "PlayerCarry",
		"PlayerDamageIndicators", "PlayerData", "PlayerFallDamage", "PlayerFlashlight",
		"PlayerInventory", "PlayerLoadout", "PlayerStats", "RemoverTool",
		"RopeTool", "SafeguardGhostView", "SafeguardHost", "SafeguardPropSafety",
		"Sandbox.AmbientOcclusion", "Sandbox.BaseWeaponModel", "Sandbox.Bloom",
		"Sandbox.BoxCollider", "Sandbox.BuilderRadialMenu", "Sandbox.CameraComponent", "Sandbox.CapsuleCollider",
		"Sandbox.CloudLoadRing", "Sandbox.DirectionalLight", "Sandbox.DragHandler", "Sandbox.Dresser",
		"Sandbox.EnvmapProbe", "Sandbox.Feed", "Sandbox.Highlight", "Sandbox.HighlightOutline",
		"Sandbox.HudLayer", "Sandbox.Inventory", "Sandbox.LineRenderer", "Sandbox.ModelCollider",
		"Sandbox.ModelHitboxes", "Sandbox.ModelRenderer", "Sandbox.Movement.MoveModeLadder", "Sandbox.Movement.MoveModeSwim",
		"Sandbox.Movement.MoveModeWalk", "Sandbox.Movement.SitMoveMode", "Sandbox.OwnerLabel", "Sandbox.ParticleEffect",
		"Sandbox.ParticleSphereEmitter", "Sandbox.ParticleSpriteRenderer", "Sandbox.PlayerController", "Sandbox.PointLight",
		"Sandbox.PressableHud", "Sandbox.Rigidbody", "Sandbox.SandboxVoice", "Sandbox.ScreenPanel",
		"Sandbox.ScreenSpaceReflections", "Sandbox.SkinnedModelRenderer", "Sandbox.SkyBox2D", "Sandbox.SoundPointComponent",
		"Sandbox.SpawnMenuHost", "Sandbox.SpawnPoint", "Sandbox.SpotLight", "Sandbox.ThumbnailCamera",
		"Sandbox.Tonemapping", "Sandbox.ToolInfoPanel", "Sandbox.UI.Nameplate", "Sandbox.UI.Notices",
		"Sandbox.UI.Scoreboard", "Sandbox.Vignette", "Sandbox.Vitals", "Sandbox.WorldPanel",
		"SelectTool", "SliderTool", "SpawnerTool", "StackTool",
		"ThrusterTool", "Toolgun", "TrailTool", "UspWeapon",
		"ViewModel", "WeldTool", "WheelTool", "WinchTool",
	};
}
