/// <summary>The settings of the whole screen, read from and written to the tool's design.</summary>
public sealed class SignScreenSettings
{
	readonly SignTool tool;

	public SignScreenSettings( SignTool target ) => tool = target;

	[Property, Title( "#sign.setting.background" ), Order( 0 )]
	public bool Background
	{
		get { return tool.Current().Background; }
		set { var d = tool.Editable(); d.Background = value; tool.Store( d ); }
	}

	[Property, Title( "#sign.setting.background_color" ), Order( 1 )]
	public Color BackgroundColor
	{
		get { return tool.Current().BackgroundColor; }
		set { var d = tool.Editable(); d.BackgroundColor = value; tool.Store( d ); }
	}

	[Property, Title( "#sign.setting.opacity" ), Range( 0, 1 ), Step( 0.05f ), Order( 2 )]
	public float Opacity
	{
		get { return tool.Current().Opacity; }
		set { var d = tool.Editable(); d.Opacity = value; tool.Store( d ); }
	}

	[Property, Title( "#sign.setting.padding" ), Range( 0, 20 ), Step( 0.5f ), Order( 3 )]
	public float Padding
	{
		get { return tool.Current().Padding; }
		set { var d = tool.Editable(); d.Padding = value; tool.Store( d ); }
	}

	[Property, Title( "#sign.setting.border" ), Range( 0, 4 ), Step( 0.1f ), Order( 4 )]
	public float Border
	{
		get { return tool.Current().Border; }
		set { var d = tool.Editable(); d.Border = value; tool.Store( d ); }
	}

	[Property, Title( "#sign.setting.border_color" ), Order( 5 )]
	public Color BorderColor
	{
		get { return tool.Current().BorderColor; }
		set { var d = tool.Editable(); d.BorderColor = value; tool.Store( d ); }
	}

	[Property, Title( "#sign.setting.two_sided" ), Order( 6 )]
	public bool TwoSided
	{
		get { return tool.Current().TwoSided; }
		set { var d = tool.Editable(); d.TwoSided = value; tool.Store( d ); }
	}

	[Property, Title( "#sign.setting.face_viewer" ), Order( 7 )]
	public bool FaceViewer
	{
		get { return tool.Current().FaceViewer; }
		set { var d = tool.Editable(); d.FaceViewer = value; tool.Store( d ); }
	}

	[Property, Title( "#sign.setting.scale" ), Range( 0.1f, 8 ), Step( 0.1f ), Order( 8 )]
	public float Scale
	{
		get { return tool.Current().Scale; }
		set { var d = tool.Editable(); d.Scale = value; tool.Store( d ); }
	}

	[Property, Title( "#sign.setting.view_distance" ), Range( 100, 10000 ), Step( 50 ), Order( 9 )]
	public float ViewDistance
	{
		get { return tool.Current().ViewDistance; }
		set { var d = tool.Editable(); d.ViewDistance = value; tool.Store( d ); }
	}
}
