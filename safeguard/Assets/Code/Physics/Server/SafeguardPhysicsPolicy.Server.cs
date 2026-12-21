using System.Text.Json;

namespace Buildkit.Safeguard;

/// <summary>
/// Reads <c>safeguard/physics-safety.json</c> into <see cref="SafeguardPhysicsRules"/>. Every field is optional; a missing
/// file or <c>{}</c> means the defaults (everything on). An unreadable or invalid file never turns protection off: the
/// first load keeps the defaults, a later reload keeps the last good rules. See Physics.md.
/// </summary>
public static class SafeguardPhysicsPolicy
{
	internal const string Path = "safeguard/physics-safety.json";

	public static SafeguardPhysicsRules Parse( string json )
	{
		using var document = JsonDocument.Parse( json );
		if ( document.RootElement.ValueKind != JsonValueKind.Object )
			throw new JsonException( "Expected a physics safety object." );

		var r = SafeguardPhysicsRules.Defaults;
		var seen = new HashSet<string>( StringComparer.Ordinal );
		foreach ( var field in document.RootElement.EnumerateObject() )
		{
			if ( !seen.Add( field.Name ) ) throw new JsonException( $"Duplicate field {field.Name}." );
			r = field.Name switch
			{
				nameof( r.Enabled ) => r with { Enabled = Bool( field ) },
				nameof( r.BlockPropDamage ) => r with { BlockPropDamage = Bool( field ) },
				nameof( r.BlockSpawnedDamage ) => r with { BlockSpawnedDamage = Bool( field ) },
				nameof( r.AllowVehicleDamage ) => r with { AllowVehicleDamage = Bool( field ) },
				nameof( r.ThrowLimit ) => r with { ThrowLimit = Bool( field ) },
				nameof( r.MaxThrowSpeed ) => r with { MaxThrowSpeed = Integer( field, 50, 10000 ) },
				nameof( r.FreezeThrowAbove ) => r with { FreezeThrowAbove = Integer( field, 0, 50000 ) },
				nameof( r.Ghosting ) => r with { Ghosting = Bool( field ) },
				nameof( r.GhostOnSpawn ) => r with { GhostOnSpawn = Bool( field ) },
				nameof( r.GhostHeld ) => r with { GhostHeld = Bool( field ) },
				nameof( r.GhostHeldRadius ) => r with { GhostHeldRadius = Integer( field, 0, 5000 ) },
				nameof( r.AntiPush ) => r with { AntiPush = Bool( field ) },
				nameof( r.PushSpeed ) => r with { PushSpeed = Integer( field, 0, 5000 ) },
				nameof( r.AntiSurf ) => r with { AntiSurf = Bool( field ) },
				nameof( r.SurfSpeed ) => r with { SurfSpeed = Integer( field, 0, 5000 ) },
				nameof( r.AntiClimb ) => r with { AntiClimb = Bool( field ) },
				nameof( r.ProtectFixtures ) => r with { ProtectFixtures = Bool( field ) },
				nameof( r.Guards ) => r with { Guards = Bool( field ) },
				nameof( r.MaxUnfrozenPerPlayer ) => r with { MaxUnfrozenPerPlayer = Integer( field, 0, 10000 ) },
				nameof( r.MaxUnfrozenTotal ) => r with { MaxUnfrozenTotal = Integer( field, 0, 100000 ) },
				nameof( r.LagFrameMs ) => r with { LagFrameMs = Integer( field, 0, 10000 ) },
				nameof( r.LagFrames ) => r with { LagFrames = Integer( field, 1, 600 ) },
				nameof( r.LagAction ) => r with { LagAction = LagAction( field ) },
				nameof( r.CollisionSpamPerSecond ) => r with { CollisionSpamPerSecond = Integer( field, 0, 100000 ) },
				nameof( r.Pickups ) => r with { Pickups = Bool( field ) },
				nameof( r.PickupLifetime ) => r with { PickupLifetime = Integer( field, 0, 86400 ) },
				nameof( r.PickupMergeRadius ) => r with { PickupMergeRadius = Integer( field, 0, 2000 ) },
				nameof( r.PickupAreaRadius ) => r with { PickupAreaRadius = Integer( field, 0, 10000 ) },
				nameof( r.PickupsPerArea ) => r with { PickupsPerArea = Integer( field, 0, 1000 ) },
				nameof( r.MaxPickupsTotal ) => r with { MaxPickupsTotal = Integer( field, 0, 10000 ) },
				nameof( r.PickupMaxSpeed ) => r with { PickupMaxSpeed = Integer( field, 0, 10000 ) },
				_ => throw new JsonException( $"Unknown field {field.Name}." ),
			};
		}
		if ( r.FreezeThrowAbove > 0 && r.FreezeThrowAbove < r.MaxThrowSpeed )
			throw new JsonException( "FreezeThrowAbove must be 0 or at least MaxThrowSpeed." );
		return r;
	}

	private static int Integer( JsonProperty field, int min, int max )
	{
		if ( field.Value.ValueKind != JsonValueKind.Number || !field.Value.TryGetInt32( out var value )
			|| value < min || value > max )
			throw new JsonException( $"{field.Name} must be an integer from {min} to {max}." );
		return value;
	}

	/// <summary>Validate an entire JSON policy before replacing host rules. No disk writes.</summary>
	public static bool TryConfigure( string json, out string error )
	{
		error = null;
		if ( !Networking.IsHost ) { error = "Host only."; return false; }
		if ( string.IsNullOrWhiteSpace( json ) ) { error = "Expected a JSON object."; return false; }
		try
		{
			var next = Parse( json );
			SafeguardPhysics.Apply( next );
			SafeguardPhysics.RulesSource = "host API";
			return true;
		}
		catch ( JsonException ex ) { error = ex.Message; return false; }
	}

	private static bool Bool( JsonProperty field ) => field.Value.ValueKind switch
	{
		JsonValueKind.True => true,
		JsonValueKind.False => false,
		_ => throw new JsonException( $"{field.Name} must be true or false." ),
	};

	private static SafeguardLagAction LagAction( JsonProperty field ) => field.Value.ValueKind == JsonValueKind.String
		? field.Value.GetString() switch
		{
			"Freeze" => SafeguardLagAction.Freeze,
			"Remove" => SafeguardLagAction.Remove,
			_ => throw new JsonException( "LagAction must be \"Freeze\" or \"Remove\"." ),
		}
		: throw new JsonException( "LagAction must be \"Freeze\" or \"Remove\"." );

	/// <summary>Read the file. True with the rules on success (missing file = defaults); false with a reason otherwise.</summary>
	internal static bool TryRead( out SafeguardPhysicsRules rules, out string error )
	{
		rules = null;
		error = null;
		try
		{
			var data = FileSystem.Data;
			if ( !data.FileExists( Path ) )
			{
				rules = SafeguardPhysicsRules.Defaults;
				return true;
			}
			var json = data.ReadAllText( Path );
			if ( json is null ) { error = $"Cannot read {Path}."; return false; }
			rules = Parse( json );
			return true;
		}
		catch ( JsonException e )
		{
			error = $"Invalid {Path}: {e.Message} See Physics.md.";
			return false;
		}
		catch ( Exception )
		{
			error = $"Cannot read {Path}.";
			return false;
		}
	}

	/// <summary>Host: read and publish. A failure keeps the rules already active (the defaults on first load).</summary>
	internal static bool Reload( out string message )
	{
		if ( !TryRead( out var next, out var error ) )
		{
			message = $"{error} Keeping the active rules ({SafeguardPhysics.RulesSource}).";
			return false;
		}
		SafeguardPhysics.Apply( next );
		SafeguardPhysics.RulesSource = FileSystem.Data.FileExists( Path ) ? Path : "defaults (no file)";
		message = $"Prop safety rules loaded from {SafeguardPhysics.RulesSource}.";
		return true;
	}

	[ConCmd( "safeguard_physics_reload", ConVarFlags.Server | ConVarFlags.Admin, Help = "Validate and reload safeguard/physics-safety.json (prop safety). An invalid file keeps the active rules." )]
	internal static void ReloadCommand()
	{
		if ( !Networking.IsHost ) return;
		var ok = Reload( out var message );
		if ( ok ) Log.Info( $"[safeguard.physics] {message}" );
		else Log.Warning( $"[safeguard.physics] {message}" );
	}
}
