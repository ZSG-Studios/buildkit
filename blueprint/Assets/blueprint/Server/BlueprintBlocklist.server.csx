//
// Host only. The same component blocklist as Sandbox's Duplicator (DuplicationData.BlockedComponents),
// which it keeps private, so Blueprint checks it again here: scene setup, playback, actions and player
// state never go into or come out of a blueprint.
//

using Sandbox.ActionGraphs;

/// <summary>
/// Finds components no blueprint may carry.
/// </summary>
public static class BlueprintBlocklist
{
	/// <summary>
	/// True when <paramref name="component"/> is one of the Duplicator's blocked kinds.
	/// </summary>
	public static bool IsBlocked( Component component )
	{
		return component is MeshComponent or HammerMesh or Terrain or MapInstance or MapObjectComponent
			or SceneInformation or SkyBox2D or Skybox3D or MapSkybox3D
			or LightProbeVolume or IndirectLightVolume or VolumetricFogController
			or GradientFog or CubemapFog
			or PostProcessVolume or DefaultTonemapping
			or ScreenPanel or WorldInput or AudioListener or Voice
			or CameraViewSystem or DeathCameraTarget
			or MoviePlayer or ActionsInvoker or SimpleActionComponent
			or NetworkHelper or SpawnPoint or PlayerController
			or Player or PlayerData or PlayerInventory or PlayerLoadout or PlayerStats
			or PlayerObserver or PlayerCarry or PlayerFlashlight or PlayerDamageIndicators or PlayerFallDamage;
	}

	/// <summary>
	/// The first blocked component on <paramref name="root"/> or anything under it, or null.
	/// Disabled objects and components count too.
	/// </summary>
	public static Component FindBlocked( GameObject root )
	{
		if ( !root.IsValid() ) return null;

		foreach ( var component in root.GetComponentsInChildren<Component>( true, true ) )
		{
			// Avoid a script call for the common stock components. Continue checking
			// the rest of this root, including disabled siblings and descendants.
			if ( component is Prop or Rigidbody or BoxCollider or Ownable ) continue;
			if ( IsBlocked( component ) ) return component;
		}

		return null;
	}

	/// <summary>
	/// The first blocked component on any of <paramref name="roots"/>, or null.
	/// </summary>
	public static Component FindBlocked( IEnumerable<GameObject> roots )
	{
		foreach ( var root in roots )
		{
			var blocked = FindBlocked( root );
			if ( blocked is not null ) return blocked;
		}

		return null;
	}
}
