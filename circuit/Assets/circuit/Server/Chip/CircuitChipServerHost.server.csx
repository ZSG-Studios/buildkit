//
// Host only: this file runs on the host and is never sent to clients.
// Startup code below plugs the host side of Chip into CircuitChipHost's hooks.
//

var chipCallbacks = new CircuitChipServerCallbacks();
CircuitChipHost.Hooks().Evaluate = chipCallbacks.Evaluate;
CircuitChipHost.Hooks().Think = chipCallbacks.Think;
CircuitChipHost.Hooks().Removed = chipCallbacks.Removed;
CircuitChipHost.Hooks().Chat = chipCallbacks.Chat;
CircuitChipHost.Hooks().Upload = chipCallbacks.Upload;
CircuitChipHost.Hooks().Check = chipCallbacks.Check;
CircuitChipHost.Hooks().Reset = chipCallbacks.Reset;
CircuitSystem.State().AfterThink = chipCallbacks.AfterThink;
CircuitSystem.State().Chat = chipCallbacks.ChatAll;

/// <summary>
/// Named instance callbacks keep the host hooks independent of startup script closures.
/// </summary>
public sealed class CircuitChipServerCallbacks
{
	public void Evaluate( CircuitChipComponent chip ) => CircuitChipSystem.Evaluate( chip );
	public void Think( CircuitChipComponent chip, float delta ) => CircuitChipSystem.Think( chip, delta );
	public void Removed( CircuitChipComponent chip ) => CircuitChipSystem.Removed( chip );
	public bool Chat( CircuitChipComponent chip, Connection sender, string message ) => CircuitChipSystem.Chat( chip, sender, message );
	public CircuitChipResult Upload( CircuitChipRequest request ) => CircuitChipUploads.Upload( request );
	public CircuitChipResult Check( CircuitChipRequest request ) => CircuitChipUploads.Check( request );
	public CircuitChipResult Reset( CircuitChipRequest request ) => CircuitChipUploads.Reset( request );
	public void AfterThink( float delta ) => CircuitChipSystem.Step( delta );
	public bool ChatAll( Connection sender, string message ) => CircuitChipSystem.ChatAll( sender, message );
}
