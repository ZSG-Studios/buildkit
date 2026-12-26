/// <summary>
/// One value travelling through Circuit: a number, bool, string, vector, angle, entity, array or
/// table. Values never change once made, so a gate can hand the same value to many inputs.
/// Use the <c>Of</c> factories to make one and <see cref="Same"/> to compare.
/// </summary>
public sealed class CircuitValue
{
	/// <summary>
	/// The most characters a String value keeps. Longer text is cut.
	/// </summary>
	public const int MaxTextLength = 4096;

	/// <summary>
	/// The most entries an Array or Table value keeps. Extra entries are dropped.
	/// </summary>
	public const int MaxItems = 1024;

	static readonly List<CircuitValue> noItems = new();
	static readonly Dictionary<string, CircuitValue> noFields = new();

	CircuitType type;
	double number;
	string text = "";
	Vector3 vector;
	Angles angle;
	GameObject entity;
	IReadOnlyList<CircuitValue> items = noItems;
	IReadOnlyDictionary<string, CircuitValue> fields = noFields;

	CircuitValue( CircuitType type ) { this.type = type; }

	/// <summary>
	/// What kind of value this is.
	/// </summary>
	public CircuitType Type => type;

	/// <summary>
	/// The number for Number values, and 1 or 0 for Bool values.
	/// </summary>
	public double Number => number;

	/// <summary>
	/// The text of a String value, otherwise empty.
	/// </summary>
	public string Text => text;

	/// <summary>
	/// The vector of a Vector value.
	/// </summary>
	public Vector3 Vector => vector;

	/// <summary>
	/// The angles of an Angle value.
	/// </summary>
	public Angles Angle => angle;

	/// <summary>
	/// The object of an Entity value, or null.
	/// </summary>
	public GameObject Entity => entity;

	/// <summary>
	/// The entries of an Array value, otherwise empty. Don't change the list.
	/// </summary>
	public IReadOnlyList<CircuitValue> Items => items;

	/// <summary>
	/// The entries of a Table value, otherwise empty. Don't change the dictionary.
	/// </summary>
	public IReadOnlyDictionary<string, CircuitValue> Fields => fields;

	/// <summary>
	/// Whether this value counts as on: a non-zero number, true, non-empty text or a valid entity.
	/// </summary>
	public bool IsOn
	{
		get
		{
			switch ( Type )
			{
				case CircuitType.Number:
				case CircuitType.Bool: return Number != 0 && !double.IsNaN( Number );
				case CircuitType.String: return Text.Length > 0;
				case CircuitType.Vector: return Vector != Vector3.Zero;
				case CircuitType.Angle: return Angle != Angles.Zero;
				case CircuitType.Entity: return Entity.IsValid();
				case CircuitType.Array: return Items.Count > 0;
				default: return Fields.Count > 0;
			}
		}
	}

	/// <summary>
	/// A Number value. Infinities and NaN become 0, so one bad division can't poison a whole circuit.
	/// </summary>
	public static CircuitValue Of( double number )
	{
		return new CircuitValue( CircuitType.Number ) { number = double.IsFinite( number ) ? number : 0 };
	}

	/// <summary>
	/// A Bool value.
	/// </summary>
	public static CircuitValue Of( bool on ) => new CircuitValue( CircuitType.Bool ) { number = on ? 1 : 0 };

	/// <summary>
	/// A String value, cut to <see cref="MaxTextLength"/>.
	/// </summary>
	public static CircuitValue Of( string text )
	{
		text ??= "";
		if ( text.Length > MaxTextLength ) text = text.Substring( 0, MaxTextLength );

		return new CircuitValue( CircuitType.String ) { text = text };
	}

	/// <summary>
	/// A Vector value. Infinite and NaN axes become 0, like numbers.
	/// </summary>
	public static CircuitValue Of( Vector3 vector ) => new CircuitValue( CircuitType.Vector ) { vector = new Vector3( Finite( vector.x ), Finite( vector.y ), Finite( vector.z ) ) };

	/// <summary>
	/// An Angle value. Infinite and NaN axes become 0, like numbers.
	/// </summary>
	public static CircuitValue Of( Angles angle ) => new CircuitValue( CircuitType.Angle ) { angle = new Angles( Finite( angle.pitch ), Finite( angle.yaw ), Finite( angle.roll ) ) };

	static float Finite( float value ) => float.IsFinite( value ) ? value : 0;

	/// <summary>
	/// An Entity value. A destroyed object reads as no object.
	/// </summary>
	public static CircuitValue Of( GameObject entity ) => new CircuitValue( CircuitType.Entity ) { entity = entity.IsValid() ? entity : null };

	/// <summary>
	/// An Array value holding the first <see cref="MaxItems"/> of <paramref name="items"/>. Null entries are skipped.
	/// </summary>
	public static CircuitValue ArrayOf( IEnumerable<CircuitValue> items )
	{
		var list = new List<CircuitValue>();
		if ( items is not null )
		{
			foreach ( var item in items )
			{
				if ( item is null ) continue;
				if ( list.Count >= MaxItems ) break;
				list.Add( item );
			}
		}

		return new CircuitValue( CircuitType.Array ) { items = list };
	}

	/// <summary>
	/// A Table value holding up to <see cref="MaxItems"/> entries of <paramref name="fields"/>. Null keys and values are skipped.
	/// </summary>
	public static CircuitValue TableOf( IEnumerable<KeyValuePair<string, CircuitValue>> fields )
	{
		var table = new Dictionary<string, CircuitValue>();
		if ( fields is not null )
		{
			foreach ( var field in fields )
			{
				if ( field.Key is null || field.Value is null ) continue;
				if ( table.Count >= MaxItems && !table.ContainsKey( field.Key ) ) break;
				table[field.Key] = field.Value;
			}
		}

		return new CircuitValue( CircuitType.Table ) { fields = table };
	}

	/// <summary>
	/// The value an unwired input of this kind holds: zero, off, empty or no object.
	/// </summary>
	public static CircuitValue Default( CircuitType type )
	{
		switch ( type )
		{
			case CircuitType.Number: return Of( 0.0 );
			case CircuitType.Bool: return Of( false );
			case CircuitType.String: return Of( "" );
			case CircuitType.Vector: return Of( Vector3.Zero );
			case CircuitType.Angle: return Of( Angles.Zero );
			case CircuitType.Entity: return Of( (GameObject)null );
			case CircuitType.Array: return ArrayOf( null );
			default: return TableOf( null );
		}
	}

	/// <summary>
	/// This value as kind <paramref name="type"/>, by the rules of <see cref="CircuitTypes.Compatible"/>:
	/// itself when it already is, and the default of <paramref name="type"/> when there is no sensible reading.
	/// Where a player is or looks stays zero unless the server allows hidden players. Wires go through
	/// <see cref="CircuitSight"/>, which also gives it when the part can see them.
	/// </summary>
	public CircuitValue To( CircuitType type )
	{
		if ( Type == type ) return this;
		if ( type == CircuitType.Bool ) return Of( IsOn );
		if ( type == CircuitType.String ) return Of( Words() );
		if ( type == CircuitType.Array )
			return Type == CircuitType.Table || Type == CircuitType.Entity && !Entity.IsValid() ? Default( type ) : ArrayOf( new[] { this } );
		if ( Type == CircuitType.Array )
		{
			var first = First();
			return first is null || first.Type == CircuitType.Array ? Default( type ) : first.To( type );
		}
		if ( !CircuitTypes.Compatible( Type, type ) ) return Default( type );
		if ( Type == CircuitType.Entity && type != CircuitType.Number )
			return CircuitSight.IsPlayer( Entity ) && CircuitHost.Limits()?.AllowHiddenPlayers != true ? Default( type ) : Placed( type );

		if ( type == CircuitType.Number ) return Of( Amount() );
		if ( type == CircuitType.Vector )
			return Type == CircuitType.Angle ? Of( Angle.Forward ) : Of( Vector3.One * (float)Number );
		// Angle, from a direction or a yaw.
		if ( Type == CircuitType.Vector ) return Of( Vector.IsNearZeroLength ? Angles.Zero : Rotation.LookAt( Vector ).Angles() );
		return Of( new Angles( 0, (float)Number, 0 ) );
	}

	/// <summary>The first entry of a list, looking through lists in lists, or null when there is none.</summary>
	public CircuitValue First()
	{
		var value = this;
		for ( var depth = 0; depth < 8 && value.Type == CircuitType.Array; depth++ )
		{
			if ( value.Items.Count == 0 ) return null;
			value = value.Items[0];
		}
		return value;
	}

	/// <summary>Where an object is or which way it faces, without asking whether anybody may know.
	/// Check <see cref="CircuitSight"/> first.</summary>
	public CircuitValue Placed( CircuitType type )
	{
		if ( !Entity.IsValid() ) return Default( type );
		if ( type == CircuitType.Vector ) return Of( Entity.WorldPosition );
		if ( type != CircuitType.Angle ) return Default( type );
		var player = Entity.GetComponent<Player>();
		return Of( player.IsValid() ? player.EyeTransform.Rotation.Angles() : Entity.WorldRotation.Angles() );
	}

	double Amount()
	{
		switch ( Type )
		{
			case CircuitType.String:
				return double.TryParse( Text, System.Globalization.NumberStyles.Float,
					System.Globalization.CultureInfo.InvariantCulture, out var parsed ) ? parsed : 0;
			case CircuitType.Vector: return Vector.Length;
			case CircuitType.Angle: return Angle.yaw;
			case CircuitType.Entity: return Entity.IsValid() ? 1 : 0;
			default: return Number;
		}
	}

	/// <summary>The value as readable text: a player gives their name, a list its entries.</summary>
	public string Words()
	{
		if ( Type == CircuitType.String ) return Text;
		if ( Type == CircuitType.Entity )
		{
			if ( !Entity.IsValid() ) return "";
			var player = Entity.GetComponent<Player>();
			return (player.IsValid() ? player.Network.Owner?.DisplayName : null) ?? CircuitNames.Of( Entity );
		}
		if ( Type != CircuitType.Array ) return ToString();

		var text = new System.Text.StringBuilder();
		foreach ( var item in Items )
		{
			if ( text.Length >= MaxTextLength ) break;
			if ( text.Length > 0 ) text.Append( ", " );
			// A list in a list shows its size, so nesting can't grow the work.
			text.Append( item.Type == CircuitType.Array ? item.ToString() : item.Words() );
		}
		return text.ToString();
	}

	/// <summary>
	/// The rule from before free connections: Number and Bool into each other, and the default for any
	/// other pair. For values a part or chip writes to its own typed output.
	/// </summary>
	public CircuitValue Strict( CircuitType type )
	{
		if ( Type == type ) return this;
		if ( type == CircuitType.Bool && Type == CircuitType.Number ) return Of( IsOn );
		if ( type == CircuitType.Number && Type == CircuitType.Bool ) return Of( Number );

		return Default( type );
	}

	/// <summary>
	/// Whether <paramref name="other"/> holds the same value. Arrays and tables compare their entries.
	/// </summary>
	public bool Same( CircuitValue other )
	{
		if ( this == other ) return true;
		if ( other is null || other.Type != Type ) return false;

		switch ( Type )
		{
			case CircuitType.Number:
			case CircuitType.Bool: return Number == other.Number;
			case CircuitType.String: return string.Equals( Text, other.Text, StringComparison.Ordinal );
			case CircuitType.Vector: return Vector == other.Vector;
			case CircuitType.Angle: return Angle == other.Angle;
			case CircuitType.Entity: return Entity == other.Entity;
			case CircuitType.Array: return SameItems( other );
			default: return SameFields( other );
		}
	}

	bool SameItems( CircuitValue other )
	{
		if ( Items.Count != other.Items.Count ) return false;
		for ( var i = 0; i < Items.Count; i++ )
		{
			if ( !Items[i].Same( other.Items[i] ) ) return false;
		}

		return true;
	}

	bool SameFields( CircuitValue other )
	{
		if ( Fields.Count != other.Fields.Count ) return false;
		foreach ( var field in Fields )
		{
			if ( !other.Fields.TryGetValue( field.Key, out var value ) || !field.Value.Same( value ) ) return false;
		}

		return true;
	}

	/// <summary>
	/// A short readout of the value, as Wire shows it.
	/// </summary>
	public override string ToString()
	{
		switch ( Type )
		{
			case CircuitType.Number: return Number.ToString( "0.###", System.Globalization.CultureInfo.InvariantCulture );
			case CircuitType.Bool: return IsOn ? "true" : "false";
			case CircuitType.String: return "\"" + (Text.Length > 32 ? Text.Substring( 0, 32 ) + "…" : Text) + "\"";
			case CircuitType.Vector: return $"[{Vector.x:0.##}, {Vector.y:0.##}, {Vector.z:0.##}]";
			case CircuitType.Angle: return $"({Angle.pitch:0.##}, {Angle.yaw:0.##}, {Angle.roll:0.##})";
			case CircuitType.Entity: return Entity.IsValid() ? CircuitNames.Of( Entity ) : "-";
			case CircuitType.Array: return $"[{Items.Count}]";
			default: return $"{{{Fields.Count}}}";
		}
	}
}
