/// <summary>The third-person pose for one held item, given to the player graph's "hold_pose" slot. First
/// person has its own hands and never uses it.</summary>
public sealed class AccessHandPose
{
	const string Slot = "hold_pose";
	SkinnedModelRenderer body;

	public void Update( SkinnedModelRenderer target, Sandbox.Animation.Graph graph )
	{
		if ( !target.IsValid() || graph is null ) return;
		if ( body != target ) Release();
		var slots = target.Animation.ExternalGraphs;
		if ( !slots.Contains( Slot ) ) return;
		// Kept even when the slot is already filled, so a script reload still lets go of it later.
		body = target;
		// Connecting again would restart the pose every frame.
		if ( !slots.IsConnected( Slot ) ) slots.Connect( Slot, graph );
	}

	public void Release()
	{
		if ( body.IsValid() && body.Animation.ExternalGraphs.IsConnected( Slot ) )
			body.Animation.ExternalGraphs.Disconnect( Slot );
		body = null;
	}
}
