using Sandbox.UI;

/// <summary>One line in the sheet's list. An override, not a listener, so a script reload keeps it.</summary>
public sealed class SignLineRow : Panel
{
	public SignSheet Owner;
	public int Index;

	protected override void OnClick( MousePanelEvent e ) => Owner?.Select( Index );
}
