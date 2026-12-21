/// <summary>Host-only callbacks bound at script startup. Clients have no handler.</summary>
public sealed class SafeguardMenuHooks
{
	internal System.Func<Connection, SafeguardRequest, string> Handle;
}
