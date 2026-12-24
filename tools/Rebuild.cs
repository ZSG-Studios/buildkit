// Body for sbox-cli run_csharp, used by tools/Harness.ps1 while Play is stopped.
// Replacing script files one change at a time can leave old and new copies of a script type loaded
// side by side, with the host hooks of one copy pointing at dropped code ("Cannot retain the
// generated callback across this hotload"). This compiles every loaded script again into a single
// assembly and runs their startup code again, without restarting the editor.
var scripting = Game.Scripting;
var type = scripting.GetType();
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var module = type.GetProperty( "Module", flags );
var create = type.GetMethod( "CreateModule", flags );
var restore = type.GetField( "_restoreNamedFiles", flags );
var named = type.GetField( "_namedFiles", flags );
var startupErrors = type.GetField( "_fileStartupErrors", flags );
var unregister = type.GetMethod( "UnregisterAssembly", flags );
if ( module is null || create is null || restore is null || named is null || startupErrors is null || unregister is null )
	throw new Exception( "The engine's ScriptSystem changed; update tools/Rebuild.cs." );

// The engine's faulted-module recovery, plus unregistering the old assemblies first: otherwise the new ones
// migrate their static fields, and lists of script objects (the Circuit catalog) come back full of nulls.
var files = new Dictionary<string, string>( (Dictionary<string, string>)named.GetValue( scripting ), StringComparer.Ordinal );
// The engine takes changed files a batch at a time and keeps none of a batch with one broken file, so read the
// Play scripts from disk. Sandbox's own scripts are not on disk here and stay as loaded.
var assets = @"__ASSETS__";
var previous = new Dictionary<string, string>( files, StringComparer.Ordinal );
var keys = files.Keys.ToDictionary( x => x.TrimStart( '/' ), x => x, StringComparer.OrdinalIgnoreCase );
var onDisk = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
foreach ( var path in System.IO.Directory.GetFiles( assets, "*.csx", System.IO.SearchOption.AllDirectories ) )
{
	var relative = System.IO.Path.GetRelativePath( assets, path ).Replace( '\\', '/' );
	onDisk.Add( relative );
	files[keys.TryGetValue( relative, out var key ) ? key : relative.ToLowerInvariant()] = System.IO.File.ReadAllText( path );
}
var owned = new[] { "circuit", "blueprint", "stack", "align", "access", "safeguard", "sign", "surface", "buildkit_tests", "kestrel_circuit", "turret" };
foreach ( var name in files.Keys.ToArray() )
{
	var relative = name.TrimStart( '/' );
	if ( owned.Contains( relative.Split( '/' )[0], StringComparer.OrdinalIgnoreCase ) && !onDisk.Contains( relative ) ) files.Remove( name );
}
// A prefab read before the rebuild still holds the old script components. Drop the addons' cached prefab
// scenes, as the engine's prefab builder does, so the next use reads them again. Do it while their script code
// is still alive: destroying a component runs its OnDestroy.
var folders = files.Keys.Select( x => x.TrimStart( '/' ).Split( '/' )[0] + "/" ).Distinct().ToArray();
var cached = typeof( PrefabFile ).GetProperty( "CachedScene", flags );
var dropped = 0;
foreach ( var prefab in ResourceLibrary.GetAll<PrefabFile>().ToArray() )
{
	if ( !folders.Any( x => prefab.ResourcePath.StartsWith( x, StringComparison.OrdinalIgnoreCase ) ) ) continue;
	if ( cached.GetValue( prefab ) is not GameObject scene ) continue;
	// A cached prefab is a Scene, which only the engine's own destroy accepts.
	scene.GetType().GetMethod( "DestroyInternal", flags | System.Reflection.BindingFlags.Public, Type.EmptyTypes )?.Invoke( scene, null );
	cached.SetValue( prefab, null );
	dropped++;
}
// A scene system made from a script registers callbacks into this module. The editor keeps scenes open that
// nothing closes, so retire those systems first or they call disposed code on the next tick.
var systemsField = typeof( Scene ).GetField( "systems", flags );
var live = typeof( Scene ).GetProperty( "AllLive", flags | System.Reflection.BindingFlags.Static );
var forget = typeof( Scene ).GetMethods( flags | System.Reflection.BindingFlags.Public ).FirstOrDefault( x => x.Name == "RemoveObjectFromDirectory" && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType.IsAssignableFrom( typeof( GameObjectSystem ) ) );
var hooks = typeof( GameObjectSystem ).GetField( "disposables", flags );
if ( systemsField is null || live is null || forget is null || hooks is null )
	throw new Exception( "The engine's Scene changed; update tools/Rebuild.cs." );
var retired = 0;
foreach ( var scene in ((System.Collections.IEnumerable)live.GetValue( null )).Cast<Scene>().ToArray() )
{
	if ( systemsField.GetValue( scene ) is not System.Collections.IDictionary systems ) continue;
	foreach ( var key in systems.Keys.Cast<Type>().Where( x => x.Assembly.GetName().Name.StartsWith( "Sandbox.Game.Scripts", StringComparison.Ordinal ) ).ToArray() )
	{
		var system = (GameObjectSystem)systems[key];
		forget.Invoke( scene, new object[] { system } );
		try
		{
			system.Dispose();
		}
		catch ( ObjectDisposedException )
		{
			// Left by a rebuild before this one, so its own code is gone. Unhook what the engine holds for it.
			foreach ( var hook in (System.Collections.Generic.IEnumerable<IDisposable>)hooks.GetValue( system ) ) hook.Dispose();
		}
		systems.Remove( key );
		retired++;
	}
}
((IDisposable)module.GetValue( scripting )).Dispose();
unregister.Invoke( scripting, null );
// The runtime outlives the module and caches bindings to its types, as do the cached command documents.
var runtime = type.GetField( "_runtime", flags ).GetValue( scripting );
runtime.GetType().GetMethod( "ClearCaches", flags | System.Reflection.BindingFlags.Public, Type.EmptyTypes ).Invoke( runtime, null );
foreach ( var name in new[] { "_commandDocuments", "_recentDocuments" } )
{
	var cache = type.GetField( name, flags )?.GetValue( scripting );
	cache?.GetType().GetMethod( "Clear", Type.EmptyTypes )?.Invoke( cache, null );
}
module.SetValue( scripting, create.Invoke( scripting, null ) );
restore.SetValue( scripting, true );
((System.Collections.IDictionary)startupErrors.GetValue( scripting )).Clear();

// The new module starts empty, so one file that no longer compiles must not keep out the rest.
var skipped = new List<string>();
var result = scripting.LoadFiles( files );
// The first reason each file was refused; later passes only report what depended on it.
var reasons = new List<string>();
for ( var attempt = 0; attempt < 20 && !result.Published; attempt++ )
{
	var bad = result.Diagnostics
		.Select( x => x.GetType().GetProperty( "FilePath" )?.GetValue( x ) as string )
		.Where( x => x is not null && files.ContainsKey( x ) ).Distinct().ToArray();
	if ( bad.Length == 0 ) break;
	// Fall back to the version that was loaded, and drop the file only when that fails too.
	foreach ( var name in bad )
	{
		if ( !skipped.Contains( name ) )
		{
			skipped.Add( name );
			reasons.Add( result.Diagnostics.First( x => x.GetType().GetProperty( "FilePath" )?.GetValue( x ) as string == name ).ToString() );
		}
		if ( previous.TryGetValue( name, out var old ) && old != files[name] ) files[name] = old;
		else files.Remove( name );
	}
	result = scripting.LoadFiles( files );
}

return new { retired, dropped, files = files.Count, published = result.Published, skipped, errors = reasons.Concat( result.Diagnostics.Select( x => x.ToString() ) ).Distinct().Take( 20 ).ToArray() };
