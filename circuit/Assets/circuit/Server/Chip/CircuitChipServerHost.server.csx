//
// Host only: this file runs on the host and is never sent to clients.
// Startup code below plugs the host side of Chip into CircuitChipHost's hooks.
//

var chipCallbacks = new CircuitChipServerCallbacks();
CircuitChipHost.Hooks().Host = chipCallbacks;
CircuitSystem.State().Chips = new CircuitChipServerTicks();

/// <summary>
/// Named instance callbacks keep the host hooks independent of startup script closures.
/// </summary>
public sealed class CircuitChipServerCallbacks : CircuitChipHostApi
{
	public override void Evaluate( CircuitChipComponent chip ) => CircuitChipSystem.Evaluate( chip );
	public override void Think( CircuitChipComponent chip, float delta ) => CircuitChipSystem.Think( chip, delta );
	public override void Removed( CircuitChipComponent chip ) => CircuitChipSystem.Removed( chip );
	public override void Destroyed( CircuitChipComponent chip ) => CircuitChipSystem.Destroyed( chip );
	public override bool Chat( CircuitChipComponent chip, Connection sender, string message ) => CircuitChipSystem.Chat( chip, sender, message );
	public override CircuitChipResult Upload( CircuitChipRequest request ) => CircuitChipUploads.Upload( request );
	public override CircuitChipResult Check( CircuitChipRequest request ) => CircuitChipUploads.Check( request );
	public override CircuitChipResult Reset( CircuitChipRequest request ) => CircuitChipUploads.Reset( request );
}

/// <summary>What the tick runner asks of the chips.</summary>
public sealed class CircuitChipServerTicks : CircuitChipTicks
{
	public override void AfterThink( float delta ) => CircuitChipSystem.Step( delta );
	public override bool ChatAll( Connection sender, string message ) => CircuitChipSystem.ChatAll( sender, message );
}
