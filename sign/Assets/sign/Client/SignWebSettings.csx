/// <summary>
/// The live text's address, in its own sheet so it can be left out where nothing would fetch it.
/// </summary>
public sealed class SignWebSettings
{
	readonly SignTool tool;

	public SignWebSettings( SignTool target ) => tool = target;

	[Property, Title( "#sign.setting.web" )]
	public string Web
	{
		get { return tool.Current().Web; }
		set { var d = tool.Editable(); d.Web = value; tool.Store( d ); }
	}
}
