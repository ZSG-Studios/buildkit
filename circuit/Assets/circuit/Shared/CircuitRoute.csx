/// <summary>Saved wire colour. Keep the original type and property names for existing builds.</summary>
public sealed class CircuitRoute
{
	[Property] public int Paint { get; set; }
	[Property] public bool Visible { get; set; }
	[Property] public float Width { get; set; } = 0.2f;
	[Property] public List<CircuitBend> Points { get; set; } = new();
	public bool Custom => Visible || (Points is not null && Points.Count > 0);

	/// <summary>Stable palette shared by the tool and the world drawer.</summary>
	public static Color Colour( int paint )
	{
		switch ( paint )
		{
			case 1: return "#ef4444";
			case 2: return "#ff8c32";
			case 3: return "#ffda36";
			case 4: return "#37d56c";
			case 5: return "#3478ff";
			case 6: return "#a673ff";
			case 7: return "#ff76b7";
			case 8: return Color.White;
			case 9: return Color.Black;
			default: return CircuitLook.Accent;
		}
	}
}
