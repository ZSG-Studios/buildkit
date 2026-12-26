/// <summary>One edit's bounded display receipt. Never send the private reset signature.</summary>
public sealed class CircuitEditLoss
{
	const int MaxRows = 128;
	const int MaxChars = 30000;
	const string Limit = "circuit.refuse.preview_limit";
	readonly List<string> rows = new();
	int length;
	public string Refusal { get; private set; }

	static string Kind( Component part )
	{
		if ( part is ButtonEntity ) return "Button";
		if ( part is PointLightEntity ) return "PointLight";
		if ( part is SpotLightEntity ) return "SpotLight";
		if ( part is ThrusterEntity ) return "Thruster";
		if ( part is WheelEntity ) return "Wheel";
		if ( part is CircuitDoorDevice ) return "control.door";
		return part is CircuitComponent device ? CircuitCatalog.Find( device.CatalogId )?.Id : null;
	}

	// Only canonical port identifiers from the port table or verified native slots.
	static bool Port( string id )
	{
		if ( string.IsNullOrEmpty( id ) || id.Length > 64 ) return false;
		foreach ( var c in id )
			if ( !char.IsLetterOrDigit( c ) && c != '_' ) return false;
		return true;
	}

	public bool Add( Component source, string output, Component target, string input, bool native )
	{
		if ( Refusal is not null ) return false;
		if ( rows.Count >= MaxRows ) { Refusal = Limit; return false; }
		var from = Kind( source );
		var to = Kind( target );
		if ( from is null || to is null || !Port( output ) || !Port( input ) )
		{
			Refusal = "circuit.refuse.no_port";
			return false;
		}
		var prefix = native ? "* " : "";
		var row = $"{prefix}{from} [{source.GameObject.Id}].{output} → {to} [{target.GameObject.Id}].{input}";
		length += row.Length + (rows.Count == 0 ? 0 : 1);
		if ( length > MaxChars ) { Refusal = Limit; return false; }
		rows.Add( row );
		return true;
	}

	public string Text() => Refusal is null ? string.Join( "\n", rows ) : null;
}
