/// <summary>The object forms and the delegate members a game wraps keep their contracts.</summary>
public static class CircuitReloadFormTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		const string id = "test.reload_form";
		var part = new CircuitReloadFormPart();
		check.True( !CircuitExtensions.RegisterPart( 1, id, "Form", "Test", "memory", "models/dev/box.vmdl", null ), "null part refused" );
		check.True( CircuitExtensions.RegisterPart( 1, id, "Form", "Test", "memory", "models/dev/box.vmdl", part ), "part registered" );
		var entry = CircuitExtensions.Find( id );
		var root = new GameObject( false, "reload_form_test" );
		try
		{
			entry.Create( root );
			check.True( part.Made == 1, "entry creates through the object" );
			check.True( entry.Settings is null && CircuitExtensions.BodyOf( id ) is null, "no settings or body unless declared" );
		}
		finally
		{
			root.Destroy();
			CircuitExtensions.Unregister( entry );
		}

		var hooks = CircuitDoorAccess.Hooks();
		if ( hooks.Host is null ) return check.Result();
		var inner = hooks.Submit;
		var seen = 0;
		System.Action<CircuitDoorPress> wrapper = request => seen++;
		try
		{
			check.True( inner is not null && hooks.Forget is not null, "readable once running" );
			hooks.Submit = wrapper;
			hooks.Press( new CircuitDoorPress() );
			check.True( seen == 1 && hooks.Submit == wrapper, "an assigned wrapper is used" );
		}
		finally { hooks.Submit = null; }
		return check.Result();
	}
}

public class CircuitReloadFormPart : CircuitExtensionPart
{
	public int Made;
	public override CircuitComponent Create( GameObject root ) { Made++; return null; }
}
