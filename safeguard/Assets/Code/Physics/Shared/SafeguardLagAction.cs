namespace Buildkit.Safeguard;

/// <summary>What the lag guard does when the host stalls.</summary>
public enum SafeguardLagAction
{
	/// <summary>Freeze every moving player-made prop that nobody holds.</summary>
	Freeze,
	/// <summary>Remove every moving player-made prop that nobody holds.</summary>
	Remove,
}
