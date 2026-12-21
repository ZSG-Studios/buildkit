/// <summary>Internal callback payload. Identity always comes from the authenticated transport.</summary>
public sealed class SafeguardRequest
{
	public string Op;
	public Guid Target;
	public Guid Recipient;
	public string Key;
	public int Value;
}
