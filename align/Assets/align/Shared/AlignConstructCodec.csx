using System.Globalization;

/// <summary>
/// Turns a construct set into one line-based string and back, so the host can send a player's
/// constructs to their client in a single RPC. Each construct carries its anchor's id and a world
/// snapshot, so a client that can't see the anchor object still draws it in the right place.
/// </summary>
public static class AlignConstructCodec
{
	const char FieldSeparator = ';';
	const char LineSeparator = '\n';
	const string ItemTag = "I";
	const string PendingTag = "P";
	const int FieldCount = 16;

	/// <summary>
	/// Encodes every construct and pending click in <paramref name="set"/>.
	/// </summary>
	public static string Encode( AlignConstructSet set )
	{
		if ( set is null ) return "";

		var lines = new List<string> { ((int)set.PendingMode).ToString( CultureInfo.InvariantCulture ) };
		foreach ( var item in set.Items ) lines.Add( EncodeOne( ItemTag, item ) );
		foreach ( var click in set.Pending ) lines.Add( EncodeOne( PendingTag, click ) );

		return string.Join( LineSeparator, lines );
	}

	/// <summary>
	/// Replaces the contents of <paramref name="into"/> with what <paramref name="data"/> describes.
	/// <paramref name="find"/> looks an anchor up by id. Lines that don't parse are skipped.
	/// </summary>
	public static void Decode( string data, System.Func<Guid, GameObject> find, AlignConstructSet into )
	{
		if ( into is null ) return;

		var items = new List<AlignConstruct>();
		var pending = new List<AlignConstruct>();
		var pendingMode = AlignPickMode.HitPosition;
		var lines = (data ?? "").Split( LineSeparator );

		if ( lines.Length > 0 && int.TryParse( lines[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var mode ) )
			pendingMode = (AlignPickMode)mode;

		for ( int i = 1; i < lines.Length; i++ )
		{
			var fields = lines[i].Split( FieldSeparator );
			if ( fields.Length != FieldCount ) continue;

			var construct = DecodeOne( fields, find );
			if ( construct is null ) continue;

			if ( fields[0] == PendingTag ) pending.Add( construct );
			else items.Add( construct );
		}

		into.Replace( items, pendingMode, pending );
	}

	static string EncodeOne( string tag, AlignConstruct c )
	{
		var anchorId = c.Anchored && c.Anchor.IsValid() ? c.Anchor.Id.ToString() : "";
		var world = c.WorldOrigin();
		var worldDirection = c.WorldDirection();

		return string.Join( FieldSeparator,
			tag, ((int)c.Kind).ToString( CultureInfo.InvariantCulture ), ((int)c.Source).ToString( CultureInfo.InvariantCulture ), anchorId,
			Number( c.LocalOrigin.x ), Number( c.LocalOrigin.y ), Number( c.LocalOrigin.z ),
			Number( c.LocalDirection.x ), Number( c.LocalDirection.y ), Number( c.LocalDirection.z ),
			Number( world.x ), Number( world.y ), Number( world.z ),
			Number( worldDirection.x ), Number( worldDirection.y ), Number( worldDirection.z ) );
	}

	static AlignConstruct DecodeOne( string[] f, System.Func<Guid, GameObject> find )
	{
		if ( !int.TryParse( f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var kind ) ) return null;
		if ( !int.TryParse( f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var source ) ) return null;

		var values = new float[12];
		for ( int i = 0; i < values.Length; i++ )
		{
			if ( !float.TryParse( f[4 + i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i] ) ) return null;
		}

		var construct = new AlignConstruct { Kind = (AlignConstructKind)kind, Source = (AlignPickMode)source };
		var anchor = Guid.TryParse( f[3], out var id ) && find is not null ? find( id ) : null;

		if ( anchor.IsValid() )
		{
			construct.Anchored = true;
			construct.Anchor = anchor;
			construct.LocalOrigin = new Vector3( values[0], values[1], values[2] );
			construct.LocalDirection = new Vector3( values[3], values[4], values[5] );
		}
		else
		{
			construct.LocalOrigin = new Vector3( values[6], values[7], values[8] );
			construct.LocalDirection = new Vector3( values[9], values[10], values[11] );
		}

		return construct;
	}

	static string Number( float value ) => value.ToString( "R", CultureInfo.InvariantCulture );
}
