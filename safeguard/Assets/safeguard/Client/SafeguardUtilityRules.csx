/// <summary>Host settings grouped by the behavior each rule controls.</summary>
public static class SafeguardUtilityRules
{
	public static void Build( SafeguardUtilityPage page, Dictionary<string, string> values, int section )
	{
		switch ( section )
		{
			case 0:
				page.Section( "#safeguard.rule.help1" );
				page.Rule( values, "Seconds", "#safeguard.rule.seconds", 1, 1, 86400 );
				page.Rule( values, "Limit", "#safeguard.rule.limit", 1, 0, 64 );
				page.Note( "#safeguard.rule.help2" );
				break;

			case 1:
				page.Section( "#safeguard.rule.help3" );
				page.Rule( values, "Enabled", "#safeguard.rule.enabled", 0 );
				page.Note( "#safeguard.rule.help4" );
				page.Section( "#safeguard.rule.help5" );
				page.Rule( values, "Ghosting", "#safeguard.rule.ghosting", 0 );
				page.Rule( values, "GhostOnSpawn", "#safeguard.rule.ghostonspawn", 0 );
				page.Rule( values, "GhostHeld", "#safeguard.rule.ghostheld", 0 );
				page.Rule( values, "GhostHeldRadius", "#safeguard.rule.ghostheldradius", 1, 0, 5000 );
				page.Note( "#safeguard.rule.help6" );
				page.Section( "#safeguard.rule.help7" );
				page.Rule( values, "AntiPush", "#safeguard.rule.antipush", 0 );
				page.Rule( values, "PushSpeed", "#safeguard.rule.pushspeed", 1, 0, 5000 );
				page.Rule( values, "AntiSurf", "#safeguard.rule.antisurf", 0 );
				page.Rule( values, "SurfSpeed", "#safeguard.rule.surfspeed", 1, 0, 5000 );
				page.Rule( values, "AntiClimb", "#safeguard.rule.anticlimb", 0 );
				page.Note( "#safeguard.rule.help8" );
				break;

			case 2:
				page.Section( "#safeguard.rule.help9" );
				page.Rule( values, "BlockPropDamage", "#safeguard.rule.blockpropdamage", 0 );
				page.Rule( values, "BlockSpawnedDamage", "#safeguard.rule.blockspawneddamage", 0 );
				page.Rule( values, "AllowVehicleDamage", "#safeguard.rule.allowvehicledamage", 0 );
				page.Note( "#safeguard.rule.help10" );
				page.Section( "#safeguard.rule.help11" );
				page.Rule( values, "ThrowLimit", "#safeguard.rule.throwlimit", 0 );
				page.Rule( values, "MaxThrowSpeed", "#safeguard.rule.maxthrowspeed", 1, 50, 10000 );
				page.Rule( values, "FreezeThrowAbove", "#safeguard.rule.freezethrowabove", 1, 0, 50000 );
				page.Note( "#safeguard.rule.help12" );
				break;

			case 3:
				page.Section( "#safeguard.rule.help13" );
				page.Rule( values, "ProtectFixtures", "#safeguard.rule.protectfixtures", 0 );
				page.Note( "#safeguard.rule.help14" );
				page.Section( "#safeguard.rule.help15" );
				page.Rule( values, "Guards", "#safeguard.rule.guards", 0 );
				page.Rule( values, "MaxUnfrozenPerPlayer", "#safeguard.rule.maxunfrozenperplayer", 1, 0, 10000 );
				page.Rule( values, "MaxUnfrozenTotal", "#safeguard.rule.maxunfrozentotal", 1, 0, 100000 );
				page.Note( "#safeguard.rule.help16" );
				// Only the Extender hears collisions, so without it neither the switch nor its limit is shown.
				if ( Game.TypeLibrary.GetType( "Buildkit.Extender.Settings" ) is not null )
				{
					page.Rule( values, "CollisionSpam", "#safeguard.rule.collisionspam", 0 );
					page.Rule( values, "CollisionSpamPerSecond", "#safeguard.rule.collisionspampersecond", 1, 0, 100000 );
				}
				page.Section( "#safeguard.rule.help17" );
				page.Rule( values, "LagFrameMs", "#safeguard.rule.lagframems", 1, 0, 10000 );
				page.Rule( values, "LagFrames", "#safeguard.rule.lagframes", 1, 1, 600 );
				page.Rule( values, "LagAction", "#safeguard.rule.lagaction", -1 );
				page.Note( "#safeguard.rule.help18" );
				break;

			case 4:
				page.Section( "#safeguard.rule.help19" );
				page.Rule( values, "Pickups", "#safeguard.rule.pickups", 0 );
				page.Rule( values, "PickupLifetime", "#safeguard.rule.pickuplifetime", 1, 0, 86400 );
				page.Rule( values, "PickupMaxSpeed", "#safeguard.rule.pickupmaxspeed", 1, 0, 10000 );
				page.Rule( values, "PickupMergeRadius", "#safeguard.rule.pickupmergeradius", 1, 0, 2000 );
				page.Note( "#safeguard.rule.help20" );
				page.Section( "#safeguard.rule.help21" );
				page.Rule( values, "PickupAreaRadius", "#safeguard.rule.pickuparearadius", 1, 0, 10000 );
				page.Rule( values, "PickupsPerArea", "#safeguard.rule.pickupsperarea", 1, 0, 1000 );
				page.Rule( values, "MaxPickupsTotal", "#safeguard.rule.maxpickupstotal", 1, 0, 10000 );
				page.Note( "#safeguard.rule.help22" );
				break;
		}
	}
}
