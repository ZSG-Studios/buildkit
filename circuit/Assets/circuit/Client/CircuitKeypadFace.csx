/// <summary>Two nearby keypads at most. The standalone visual roots never become part of a build.</summary>
public sealed class CircuitKeypadFace
{
	static readonly List<CircuitKeypadFace> visible = new();
	readonly List<ModelRenderer> caps = new();
	readonly List<TextRenderer> legends = new();
	Component owner;
	GameObject root;
	int hover = -1;
	string status;
	Vector3 dimensions;
	bool revealPending;
	int pressed = -1;
	double started;
	float travel;
	public static bool IsDetailed( Component pad )
	{
		foreach ( var face in visible )
			if ( face.owner == pad && face.root.IsValid() ) return true;
		return false;
	}

	public static void Press( Component pad, int key )
	{
		if ( !pad.IsValid() || !pad.Active || key < 0 || key >= CircuitKeypadLayout.Display ) return;
		// One local tap, independent of face detail, with no digit-specific cues.
		if ( key <= 10 ) global::Sandbox.Sound.Play( "circuit/sounds/keytap.sound" );
		foreach ( var face in visible )
		{
			if ( face.owner != pad ) continue;
			face.pressed = key;
			face.started = Time.NowDouble;
			face.dimensions = Vector3.Zero;
		}
	}

	public static void Release( Component pad )
	{
		for ( var i = visible.Count - 1; i >= 0; i-- )
		{
			var face = visible[i];
			if ( face.owner != pad && face.owner.IsValid() && face.root.IsValid() ) continue;
			if ( face.root.IsValid() ) face.root.Destroy();
			visible.RemoveAt( i );
		}
	}

	public static bool HasHousing( GameObject go ) => CircuitField.Uses( go, "keypad" ) &&
		go.GetComponent<ModelRenderer>()?.Model?.IsError == false;

	public static void Update( Component pad, int hovered, string mask )
	{
		var camera = Game.ActiveScene?.Camera;
		if ( !pad.IsValid() || !camera.IsValid() || pad.GameObject.WorldPosition.DistanceSquared( camera.WorldPosition ) > 192f * 192f ||
			!HasHousing( pad.GameObject ) )
		{
			if ( visible.Count > 0 ) Release( pad );
			return;
		}
		UpdateFace( pad, hovered, mask, CircuitKeypadLayout.Surface( pad.GameObject ) );
	}

	public static void UpdateFace( Component pad, int hovered, string mask, Transform surface )
	{
		var camera = Game.ActiveScene?.Camera;
		if ( !camera.IsValid() || !pad.IsValid() ||
			surface.Position.DistanceSquared( camera.WorldPosition ) > 192f * 192f )
		{
			if ( visible.Count > 0 ) Release( pad );
			return;
		}
		// A door carries its housing on a separate fitting. Only standalone replicas
		// need their own root renderer. Both faces use the same authored key grid.
		var standalone = pad is CircuitKeypad keypad && (keypad.CatalogId == "input.keypad" ||
			pad.GameObject.Network.Active || pad.GameObject.GetComponent<ModelRenderer>().IsValid());
		if ( !CircuitPlacement.IsFinite( surface.Position ) || !CircuitPlacement.IsFinite( surface.Rotation ) ||
			!CircuitPlacement.IsFinite( surface.Scale ) || surface.Scale.x <= 0 || surface.Scale.y <= 0 ||
			surface.Scale.z <= 0 || (standalone && !HasHousing( pad.GameObject )) )
		{
			Release( pad );
			return;
		}
		var eye = camera.WorldPosition;
		var distance = surface.Position.DistanceSquared( eye );
		CircuitKeypadFace replace = null;
		foreach ( var face in visible )
		{
			if ( !face.owner.IsValid() || !face.root.IsValid() )
			{
				replace = face;
				continue;
			}
			if ( face.owner == pad )
			{
				if ( face.caps[0].Model?.IsError != false || face.caps[12].Model?.IsError != false )
				{
					Release( pad );
					return;
				}
				face.Draw( surface, hovered, mask );
				return;
			}
			var other = face.root.WorldPosition.DistanceSquared( eye );
			if ( face.hover < 0 && (other > distance || (hovered >= 0 && replace is null)) )
			{
				replace = face;
				distance = other;
			}
		}
		if ( visible.Count >= 2 && replace is null ) return;
		if ( !CircuitField.Available( "key" ) || !CircuitField.Available( "key_wide" ) ) return;
		var model = CircuitLooks.Model( CircuitField.Root + "key.vmdl" );
		var wide = CircuitLooks.Model( CircuitField.Root + "key_wide.vmdl" );
		if ( model is null || model.IsError || wide is null || wide.IsError ) return;
		if ( visible.Count >= 2 ) Release( replace.owner );
		var next = new CircuitKeypadFace { owner = pad };
		next.Build( model, wide );
		visible.Add( next );
		next.Draw( surface, hovered, mask );
		// Text can render one update before a newly positioned model.
		next.revealPending = true;
	}

	static GameObject LocalPart( GameObject parent )
	{
		var go = parent is null ? new GameObject( true, "circuit_keypad_face" ) : new GameObject( parent, true, "key" );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		go.NetworkMode = NetworkMode.Never;
		return go;
	}

	static Color Tint( int key )
	{
		if ( key == 11 ) return new Color( 0.05f, 0.51f, 0.40f );
		if ( key == 10 || key == 13 ) return new Color( 0.56f, 0.22f, 0.18f );
		if ( key == 12 ) return new Color( 0.16f, 0.34f, 0.54f );
		return new Color( 0.145f, 0.19f, 0.24f );
	}

	void Build( Model model, Model wide )
	{
		root = LocalPart( null );
		for ( var key = 0; key <= CircuitKeypadLayout.Display; key++ )
		{
			// The display glass belongs to the housing. Only the fourteen moving keys need a cap.
			if ( key < CircuitKeypadLayout.Display )
			{
				var cap = LocalPart( root ).AddComponent<ModelRenderer>();
				cap.Model = key >= 12 ? wide : model;
				cap.Tint = Tint( key );
				caps.Add( cap );
			}
			var label = LocalPart( root ).AddComponent<TextRenderer>();
			label.Enabled = false;
			label.Billboard = TextRenderer.BillboardMode.None;
			legends.Add( label );
		}
	}

	void Draw( Transform face, int hovered, string mask )
	{
		root.WorldTransform = new Transform( face.Position, face.Rotation );
		if ( hover != hovered )
		{
			if ( hover >= 0 && hover < CircuitKeypadLayout.Display ) caps[hover].Tint = Tint( hover );
			hover = hovered;
			if ( hover >= 0 && hover < CircuitKeypadLayout.Display ) caps[hover].Tint = new Color( 0.12f, 0.64f, 0.88f );
		}
		var message = string.IsNullOrEmpty( mask ) ? "ENTER PIN" : mask;
		var resized = dimensions != face.Scale;
		var moving = pressed >= 0;
		if ( moving )
		{
			var t = (float)(Time.NowDouble - started);
			travel = Math.Clamp( Math.Min( t / 0.055f, (0.19f - t) / 0.095f ), 0f, 1f );
		}
		if ( !revealPending && !resized && !moving && message == status ) return;
		dimensions = face.Scale;
		status = message;
		for ( var key = revealPending || resized || moving ? 0 : CircuitKeypadLayout.Display; key < legends.Count; key++ )
		{
			if ( !resized && key != pressed && key != CircuitKeypadLayout.Display )
			{
				if ( revealPending ) legends[key].Enabled = true;
				continue;
			}
			var width = CircuitKeypadLayout.Width( key, true ) * dimensions.y;
			var height = (key == CircuitKeypadLayout.Display ? 0.065f : 0.1184f) * dimensions.z;
			var top = face.PointToWorld( key == CircuitKeypadLayout.Display && owner.IsValid() && CircuitField.Uses( owner.GameObject, "keypad" )
				? CircuitKeypadLayout.WallDisplay : CircuitKeypadLayout.Centre( key, true ) );
			if ( key == pressed ) top -= face.Rotation.Forward * (dimensions.x * 0.55294f * travel);
			var normal = face.Rotation.Forward;
			if ( key < CircuitKeypadLayout.Display )
			{
				var bounds = caps[key].Model.Bounds;
				var ratio = new Vector3( dimensions.x / bounds.Size.x, width / bounds.Size.y, height / bounds.Size.z );
				var centre = top - normal * (dimensions.x * 0.5f) - face.Rotation * (bounds.Center * ratio);
				caps[key].GameObject.WorldTransform = new Transform( centre, face.Rotation, ratio );
			}
			var text = key < 10 ? key.ToString() : key == 10 ? "<" : key == 11 ? "OK" : key == 12 ? "SET" : key == 13 ? "RESET" : status;
			var ink = key != CircuitKeypadLayout.Display ? Color.White :
				status == "DENIED" ? new Color( 1f, 0.24f, 0.12f ) :
				status == "GRANTED" || status == "PIN SET" || status == "CLEARED" ?
				new Color( 0.36f, 1f, 0.65f ) : new Color( 1f, 0.72f, 0.29f );
			var label = legends[key];
			label.TextScope = key < CircuitKeypadLayout.Display
				? new TextRendering.Scope( text, ink, 32f, "Inter" )
				{
					FontWeight = 700,
					Outline = new TextRendering.Outline { Enabled = true, Size = 1.5f, Color = Color.Black }
				}
				: new TextRendering.Scope( text, ink, 32f, "Inter" ) { FontWeight = 700 };
			var extent = label.TextScope.Measure();
			var scale = Math.Min( width * 0.82f / Math.Max( 1f, extent.x ), height * 0.85f / Math.Max( 1f, extent.y ) );
			label.GameObject.WorldTransform = new Transform( top + normal * 0.025f, Rotation.LookAt( -normal, face.Rotation.Up ), scale );
			if ( revealPending ) label.Enabled = true;
		}
		revealPending = false;
		if ( moving && Time.NowDouble - started >= 0.19 ) pressed = -1;
	}
}
