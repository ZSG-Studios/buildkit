/// <summary>The settings of one line, read from and written to the tool's design.</summary>
public sealed class SignLineSettings
{
	readonly SignTool tool;
	readonly int index;

	public SignLineSettings( SignTool target, int line )
	{
		tool = target;
		index = line;
	}

	SignLine Read()
	{
		var lines = tool.Current().Lines;
		return index >= 0 && index < lines.Count ? lines[index] : new SignLine();
	}

	SignDesign Edit( out SignLine line )
	{
		var design = tool.Editable();
		line = index >= 0 && index < design.Lines.Count ? design.Lines[index] : null;
		return line is null ? null : design;
	}

	[Property, Title( "#sign.setting.text" ), Order( 0 )]
	public string Text
	{
		get { return Read().Text; }
		set { if ( Edit( out var line ) is { } d ) { line.Text = value; tool.Store( d ); } }
	}

	[Property, Title( "#sign.setting.size" ), Range( 1, 64 ), Step( 0.5f ), Order( 1 )]
	public float Size
	{
		get { return Read().Size; }
		set { if ( Edit( out var line ) is { } d ) { line.Size = value; tool.Store( d ); } }
	}

	[Property, Title( "#sign.setting.color" ), Order( 2 )]
	public Color Color
	{
		get { return Read().Color; }
		set { if ( Edit( out var line ) is { } d ) { line.Color = value; tool.Store( d ); } }
	}

	[Property, Title( "#sign.setting.font" ), Order( 3 )]
	public SignFont Font
	{
		get { return FontOf( Read().Font ); }
		set { if ( Edit( out var line ) is { } d ) { line.Font = FontName( value ); tool.Store( d ); } }
	}

	static string FontName( SignFont font ) => font switch
	{
		SignFont.Inter => "Inter",
		SignFont.Roboto => "Roboto",
		SignFont.RobotoMono => "Roboto Mono",
		_ => "Poppins"
	};

	static SignFont FontOf( string name ) => name switch
	{
		"Inter" => SignFont.Inter,
		"Roboto" => SignFont.Roboto,
		"Roboto Mono" => SignFont.RobotoMono,
		_ => SignFont.Poppins
	};

	[Property, Title( "#sign.setting.bold" ), Order( 4 )]
	public bool Bold
	{
		get { return Read().Bold; }
		set { if ( Edit( out var line ) is { } d ) { line.Bold = value; tool.Store( d ); } }
	}

	[Property, Title( "#sign.setting.italic" ), Order( 5 )]
	public bool Italic
	{
		get { return Read().Italic; }
		set { if ( Edit( out var line ) is { } d ) { line.Italic = value; tool.Store( d ); } }
	}

	[Property, Title( "#sign.setting.outline" ), Order( 6 )]
	public bool Outline
	{
		get { return Read().Outline; }
		set { if ( Edit( out var line ) is { } d ) { line.Outline = value; tool.Store( d ); } }
	}

	[Property, Title( "#sign.setting.outline_color" ), Order( 7 )]
	public Color OutlineColor
	{
		get { return Read().OutlineColor; }
		set { if ( Edit( out var line ) is { } d ) { line.OutlineColor = value; tool.Store( d ); } }
	}

	[Property, Title( "#sign.setting.shadow" ), Order( 8 )]
	public bool Shadow
	{
		get { return Read().Shadow; }
		set { if ( Edit( out var line ) is { } d ) { line.Shadow = value; tool.Store( d ); } }
	}

	[Property, Title( "#sign.setting.align" ), Order( 9 )]
	public SignAlign Align
	{
		get { return Read().Align; }
		set { if ( Edit( out var line ) is { } d ) { line.Align = value; tool.Store( d ); } }
	}

	[Property, Title( "#sign.setting.effect" ), Order( 10 )]
	public SignEffect Effect
	{
		get { return Read().Effect; }
		set { if ( Edit( out var line ) is { } d ) { line.Effect = value; tool.Store( d ); } }
	}
}
