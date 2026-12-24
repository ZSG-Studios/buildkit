/// <summary>Read and update host rules after checking administrator permission.</summary>
internal static class SafeguardAdminRules
{
	internal static bool SetRule( SafeguardHost host, string key, int value )
	{
		var r = host.Physics.Rules;
		if ( key == "Seconds" && value >= 1 && value <= 86400 ) { host.Seconds = value; return true; }
		if ( key == "Limit" && value >= 0 && value <= 64 ) { host.ApplyLimit( value ); return true; }
		if ( key == "MaxThrowSpeed" && r.FreezeThrowAbove > 0 && value > r.FreezeThrowAbove ) return false;
		if ( key == "FreezeThrowAbove" && value != 0 && value < r.MaxThrowSpeed ) return false;
		if ( key == "Enabled" && value >= 0 && value <= 1 ) { r.Enabled = value == 1; return true; }
		if ( key == "BlockPropDamage" && value >= 0 && value <= 1 ) { r.BlockPropDamage = value == 1; return true; }
		if ( key == "BlockSpawnedDamage" && value >= 0 && value <= 1 ) { r.BlockSpawnedDamage = value == 1; return true; }
		if ( key == "AllowVehicleDamage" && value >= 0 && value <= 1 ) { r.AllowVehicleDamage = value == 1; return true; }
		if ( key == "ThrowLimit" && value >= 0 && value <= 1 ) { r.ThrowLimit = value == 1; return true; }
		if ( key == "MaxThrowSpeed" && value >= 50 && value <= 10000 ) { r.MaxThrowSpeed = value; return true; }
		if ( key == "FreezeThrowAbove" && value >= 0 && value <= 50000 ) { r.FreezeThrowAbove = value; return true; }
		if ( key == "Ghosting" && value >= 0 && value <= 1 ) { r.Ghosting = value == 1; return true; }
		if ( key == "GhostOnSpawn" && value >= 0 && value <= 1 ) { r.GhostOnSpawn = value == 1; return true; }
		if ( key == "GhostHeld" && value >= 0 && value <= 1 ) { r.GhostHeld = value == 1; return true; }
		if ( key == "GhostHeldRadius" && value >= 0 && value <= 5000 ) { r.GhostHeldRadius = value; return true; }
		if ( key == "AntiPush" && value >= 0 && value <= 1 ) { r.AntiPush = value == 1; return true; }
		if ( key == "PushSpeed" && value >= 0 && value <= 5000 ) { r.PushSpeed = value; return true; }
		if ( key == "AntiSurf" && value >= 0 && value <= 1 ) { r.AntiSurf = value == 1; return true; }
		if ( key == "SurfSpeed" && value >= 0 && value <= 5000 ) { r.SurfSpeed = value; return true; }
		if ( key == "AntiClimb" && value >= 0 && value <= 1 ) { r.AntiClimb = value == 1; return true; }
		if ( key == "ProtectFixtures" && value >= 0 && value <= 1 ) { r.ProtectFixtures = value == 1; return true; }
		if ( key == "Guards" && value >= 0 && value <= 1 ) { r.Guards = value == 1; return true; }
		if ( key == "MaxUnfrozenPerPlayer" && value >= 0 && value <= 10000 ) { r.MaxUnfrozenPerPlayer = value; return true; }
		if ( key == "MaxUnfrozenTotal" && value >= 0 && value <= 100000 ) { r.MaxUnfrozenTotal = value; return true; }
		if ( key == "LagFrameMs" && value >= 0 && value <= 10000 ) { r.LagFrameMs = value; return true; }
		if ( key == "LagFrames" && value >= 1 && value <= 600 ) { r.LagFrames = value; return true; }
		if ( key == "LagAction" && value >= 0 && value <= 1 ) { r.LagAction = (SafeguardLagAction)value; return true; }
		if ( key == "CollisionSpam" && value >= 0 && value <= 1 ) { r.CollisionSpam = value == 1; return true; }
		if ( key == "CollisionSpamPerSecond" && value >= 0 && value <= 100000 ) { r.CollisionSpamPerSecond = value; return true; }
		if ( key == "Pickups" && value >= 0 && value <= 1 ) { r.Pickups = value == 1; return true; }
		if ( key == "PickupLifetime" && value >= 0 && value <= 86400 ) { r.PickupLifetime = value; return true; }
		if ( key == "PickupMergeRadius" && value >= 0 && value <= 2000 ) { r.PickupMergeRadius = value; return true; }
		if ( key == "PickupAreaRadius" && value >= 0 && value <= 10000 ) { r.PickupAreaRadius = value; return true; }
		if ( key == "PickupsPerArea" && value >= 0 && value <= 1000 ) { r.PickupsPerArea = value; return true; }
		if ( key == "MaxPickupsTotal" && value >= 0 && value <= 10000 ) { r.MaxPickupsTotal = value; return true; }
		if ( key == "PickupMaxSpeed" && value >= 0 && value <= 10000 ) { r.PickupMaxSpeed = value; return true; }
		return false;
	}

	internal static void AppendRules( SafeguardHost host, List<string> lines )
	{
		var r = host.Physics.Rules;
		lines.Add( "Seconds=" + host.Seconds );
		lines.Add( "Limit=" + host.Limit );
		lines.Add( "Enabled=" + (r.Enabled ? 1 : 0) );
		lines.Add( "BlockPropDamage=" + (r.BlockPropDamage ? 1 : 0) );
		lines.Add( "BlockSpawnedDamage=" + (r.BlockSpawnedDamage ? 1 : 0) );
		lines.Add( "AllowVehicleDamage=" + (r.AllowVehicleDamage ? 1 : 0) );
		lines.Add( "ThrowLimit=" + (r.ThrowLimit ? 1 : 0) );
		lines.Add( "MaxThrowSpeed=" + r.MaxThrowSpeed );
		lines.Add( "FreezeThrowAbove=" + r.FreezeThrowAbove );
		lines.Add( "Ghosting=" + (r.Ghosting ? 1 : 0) );
		lines.Add( "GhostOnSpawn=" + (r.GhostOnSpawn ? 1 : 0) );
		lines.Add( "GhostHeld=" + (r.GhostHeld ? 1 : 0) );
		lines.Add( "GhostHeldRadius=" + r.GhostHeldRadius );
		lines.Add( "AntiPush=" + (r.AntiPush ? 1 : 0) );
		lines.Add( "PushSpeed=" + r.PushSpeed );
		lines.Add( "AntiSurf=" + (r.AntiSurf ? 1 : 0) );
		lines.Add( "SurfSpeed=" + r.SurfSpeed );
		lines.Add( "AntiClimb=" + (r.AntiClimb ? 1 : 0) );
		lines.Add( "ProtectFixtures=" + (r.ProtectFixtures ? 1 : 0) );
		lines.Add( "Guards=" + (r.Guards ? 1 : 0) );
		lines.Add( "MaxUnfrozenPerPlayer=" + r.MaxUnfrozenPerPlayer );
		lines.Add( "MaxUnfrozenTotal=" + r.MaxUnfrozenTotal );
		lines.Add( "LagFrameMs=" + r.LagFrameMs );
		lines.Add( "LagFrames=" + r.LagFrames );
		lines.Add( "LagAction=" + (int)r.LagAction );
		lines.Add( "CollisionSpam=" + (r.CollisionSpam ? 1 : 0) );
		lines.Add( "CollisionSpamPerSecond=" + r.CollisionSpamPerSecond );
		lines.Add( "Pickups=" + (r.Pickups ? 1 : 0) );
		lines.Add( "PickupLifetime=" + r.PickupLifetime );
		lines.Add( "PickupMergeRadius=" + r.PickupMergeRadius );
		lines.Add( "PickupAreaRadius=" + r.PickupAreaRadius );
		lines.Add( "PickupsPerArea=" + r.PickupsPerArea );
		lines.Add( "MaxPickupsTotal=" + r.MaxPickupsTotal );
		lines.Add( "PickupMaxSpeed=" + r.PickupMaxSpeed );
	}
}
