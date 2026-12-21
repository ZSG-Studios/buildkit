/// <summary>Placement styles are fixed IDs. Clients can never request a path.</summary>
public static class CircuitDistrict
{
	public static bool Valid( int district ) => district >= 0 && district <= 3;

	public static string Path( string path, int district )
	{
		if ( !Valid( district ) || string.IsNullOrEmpty( path ) || !path.StartsWith( CircuitField.Root ) ||
			!path.EndsWith( ".vmdl" ) ) return null;
		if ( district == 0 ) return path;
		var suffix = district == 1 ? "_residential" : district == 2 ? "_commercial" : "_underground";
		return path.Substring( 0, path.Length - 5 ) + suffix + ".vmdl";
	}

	public static int Read( GameObject root ) => Identify( root?.GetComponent<ModelRenderer>( true )?.Model );

	static int Identify( Model model )
	{
		if ( model is null || model.IsError ) return 0;
		var name = model.Name;
		if ( string.IsNullOrEmpty( name ) || !name.StartsWith( CircuitField.Root ) ) return 0;
		if ( name.EndsWith( "_residential.vmdl" ) ) return 1;
		if ( name.EndsWith( "_commercial.vmdl" ) ) return 2;
		return name.EndsWith( "_underground.vmdl" ) ? 3 : 0;
	}

	public static bool Matches( Model model, string original )
	{
		if ( model is null || model.IsError || string.IsNullOrEmpty( original ) ) return false;
		if ( model.Name == original ) return true;
		var district = Identify( model );
		return district != 0 && model.Name == Path( original, district );
	}
}
