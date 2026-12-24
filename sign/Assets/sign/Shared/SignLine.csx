/// <summary>One line of a screen. Sizes are in world units before the screen's scale.</summary>
public sealed class SignLine
{
	public string Text { get; set; } = "";
	public float Size { get; set; } = 8f;
	public Color Color { get; set; } = Color.White;
	public string Font { get; set; } = "Poppins";
	public bool Bold { get; set; }
	public bool Italic { get; set; }
	public bool Outline { get; set; } = true;
	public Color OutlineColor { get; set; } = Color.Black;
	public bool Shadow { get; set; }
	public SignAlign Align { get; set; } = SignAlign.Center;
	public SignEffect Effect { get; set; } = SignEffect.None;
}
