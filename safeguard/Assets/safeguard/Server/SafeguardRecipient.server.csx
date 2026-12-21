/// <summary>A recipient occupies one slot even when both permissions are active.</summary>
public sealed class SafeguardRecipient
{
	public Connection Actor;
	public Guid Id;
	public double Locks;
	public double Collisions;
}
