using Sandbox.UI;

/// <summary>
/// One of the sheet's line buttons, named by its icon. An override, not a listener: a stored
/// callback dies at a script reload.
/// </summary>
public sealed class SignButton : UIButton
{
	public SignSheet Owner;

	// Sandbox styles its buttons by element name, which would otherwise be this class's.
	public SignButton() => ElementName = "uibutton";

	protected override void OnClick( MousePanelEvent e )
	{
		base.OnClick( e );
		if ( !Disabled ) Owner?.Press( Icon );
	}
}
