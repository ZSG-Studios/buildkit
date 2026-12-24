/// <summary>
/// The part of the view the Wire tool's port cards fill, as slopes from the eye. Range lines are cut
/// at its edges and range labels that would reach into it are left out.
/// </summary>
public sealed class CircuitDebugCover
{
	// A little more than the cards, for the line's own thickness.
	const float Margin = 0.004f;
	// Debug text is a board in the world facing the view: about this big per letter and per line at size 13.
	public const float LetterWidth = 2.4f;
	public const float LineHeight = 6f;

	readonly Vector3 eye;
	readonly Rotation view;
	readonly float left, right, bottom, top;

	public CircuitDebugCover( Vector3 eye, Rotation view, Vector3 centre, Rotation plane, float width, float height )
	{
		this.eye = eye;
		this.view = view;
		Slopes( centre, plane, width * 0.5f, height * 0.5f, out left, out right, out bottom, out top );
		left -= Margin;
		right += Margin;
		bottom -= Margin;
		top += Margin;
	}

	Vector3 Local( Vector3 world )
	{
		var offset = world - eye;
		return new Vector3( Vector3.Dot( offset, view.Forward ), Vector3.Dot( offset, view.Right ), Vector3.Dot( offset, view.Up ) );
	}

	void Slopes( Vector3 centre, Rotation plane, float width, float height, out float l, out float r, out float b, out float t )
	{
		l = float.MaxValue;
		r = float.MinValue;
		b = float.MaxValue;
		t = float.MinValue;
		for ( var i = 0; i < 4; i++ )
		{
			var at = Local( centre + plane.Right * ((i & 1) == 0 ? -width : width) + plane.Up * ((i & 2) == 0 ? -height : height) );
			var depth = Math.Max( at.x, 0.1f );
			l = Math.Min( l, at.y / depth );
			r = Math.Max( r, at.y / depth );
			b = Math.Min( b, at.z / depth );
			t = Math.Max( t, at.z / depth );
		}
	}

	/// <summary>The stretch of a line, from 0 to 1 along it, that lies over the cards.</summary>
	public bool Hidden( Vector3 from, Vector3 to, out float enter, out float leave )
	{
		var a = Local( from );
		var b = Local( to );
		float low = 0f, high = 1f;
		// Each edge of the cards, seen from the eye, is a plane; the covered stretch is inside all of them.
		bool Keep( float start, float end )
		{
			if ( start < 0 && end < 0 ) return false;
			if ( start < 0 ) low = Math.Max( low, start / (start - end) );
			else if ( end < 0 ) high = Math.Min( high, start / (start - end) );
			return low < high;
		}
		var inside = Keep( a.x - 0.1f, b.x - 0.1f )
			&& Keep( a.y - left * a.x, b.y - left * b.x ) && Keep( right * a.x - a.y, right * b.x - b.y )
			&& Keep( a.z - bottom * a.x, b.z - bottom * b.x ) && Keep( top * a.x - a.z, top * b.x - b.z );
		enter = low;
		leave = high;
		return inside;
	}

	public bool Covers( Vector3 point )
	{
		var at = Local( point );
		return at.x > 0.1f && at.y >= left * at.x && at.y <= right * at.x && at.z >= bottom * at.x && at.z <= top * at.x;
	}

	/// <summary>Whether a centred label of this many letters at this place reaches into the cards.</summary>
	public bool CoversText( Vector3 at, int letters )
	{
		Slopes( at, view, letters * LetterWidth * 0.5f, LineHeight * 0.5f, out var l, out var r, out var b, out var t );
		return Local( at ).x > 0.1f && l < right && r > left && b < top && t > bottom;
	}
}
