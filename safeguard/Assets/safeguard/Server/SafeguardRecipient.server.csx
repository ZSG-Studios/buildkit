/// <summary>A recipient occupies one slot even when all permissions are active.</summary>
public sealed class SafeguardRecipient
{
	public Connection Actor;
	public Guid Id;
	public double Locks;
	public double Collisions;
	public double Keypad;

	public bool Expired( double now ) => Locks <= now && Collisions <= now && Keypad <= now;
}
