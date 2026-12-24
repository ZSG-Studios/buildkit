using Sandbox;

namespace Buildkit.Extender;

/// <summary>Dress a character model, which scripts cannot do. It changes this machine's copy of the object.</summary>
public static class Outfits
{
	public const int MaxItems = 32;

	/// <summary>Dress <paramref name="body"/> in the clothing resources at these paths. Unknown paths are skipped.</summary>
	public static int Dress( SkinnedModelRenderer body, string[] clothing )
	{
		if ( !body.IsValid() ) throw new System.ArgumentException( "There is no model to dress." );
		if ( clothing is null || clothing.Length > MaxItems ) throw new System.ArgumentException( $"Give up to {MaxItems} items." );

		var outfit = new ClothingContainer();
		var worn = new System.Collections.Generic.HashSet<Clothing>();

		foreach ( var path in clothing )
		{
			var item = ResourceLibrary.Get<Clothing>( path );
			if ( item is not null && worn.Add( item ) ) outfit.Toggle( item );
		}

		outfit.Apply( body );
		return worn.Count;
	}
}
