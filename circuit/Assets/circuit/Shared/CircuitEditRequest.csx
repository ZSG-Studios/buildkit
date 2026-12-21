public sealed class CircuitEditRequest
{
	public Connection Caller;
	public CircuitComponent Target;
	public string Entry;
	public string Settings;
	public float Scale;
	public CircuitPlaceHooks Hooks;
	public bool Confirmed;
	// Host response only. Null means unavailable. An empty receipt means zero wire losses.
	public string LossRows;
	// Separate host response. 0 = none, 1 = automatic pair, 2 = pair and its weld.
	public int PairLoss;
}
