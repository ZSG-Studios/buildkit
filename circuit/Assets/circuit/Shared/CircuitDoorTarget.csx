/// <summary>Shared by preview and host admission. Build access alone does not confer ownership.</summary>
public static class CircuitDoorTarget
{
	public static bool OwnedBy( GameObject root, Guid callerId )
	{
		return callerId != Guid.Empty && root.IsValid() && root.GetComponent<Ownable>( true )?.Owner?.Id == callerId;
	}

	public static bool ReadyBlock( BuilderProp block, GameObject root )
	{
		if ( !root.IsValid() || !block.IsValid() || !block.Active || block.GameObject != root ) return false;
		var renderer = block.Renderer;
		var collider = block.Collider;
		if ( !renderer.IsValid() || !renderer.Active || renderer.GameObject != root ) return false;
		if ( !collider.IsValid() || !collider.Active || collider.IsTrigger || collider.GameObject != root ) return false;
		return renderer.Model is not null && !renderer.Model.IsError && collider.Model == renderer.Model;
	}

	public static GameObject Find( GameObject target, Connection caller )
	{
		if ( caller is null || caller.Id == Guid.Empty || !target.IsValid() || target.IsDestroyed ) return null;
		if ( ToolMode.IsWorldObject( target ) || target.Tags.Has( "player" ) ) return null;
		var root = target.Root;
		if ( !root.IsValid() || root.IsDestroyed || ToolMode.IsWorldObject( root ) || root.Tags.Has( "player" ) ) return null;
		var prop = root.GetComponent<Prop>( true );
		if ( prop.IsValid() )
		{
			if ( !prop.Active || prop.Model is null || prop.Model.IsError ) return null;
			if ( target.GetComponentInParent<Prop>( true ) != prop ) return null;
			if ( target.GetComponentInParent<BuilderProp>( true ).IsValid() ) return null;
		}
		else
		{
			var block = root.GetComponent<BuilderProp>( true );
			if ( !block.IsValid() || target.GetComponentInParent<BuilderProp>( true ) != block ) return null;
			if ( target.GetComponentInParent<Prop>( true ).IsValid() ) return null;
			if ( !ReadyBlock( block, root ) ) return null;
		}
		if ( root.GetComponent<CircuitComponent>( true ).IsValid() ) return null;
		if ( !OwnedBy( root, caller.Id ) || target.GetComponentInParent<Ownable>( true )?.Owner != caller ) return null;
		return OwnableExtensions.HasAccess( root, caller ) && OwnableExtensions.HasAccess( target, caller ) ? root : null;
	}
}
