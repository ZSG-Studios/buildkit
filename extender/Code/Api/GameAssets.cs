using System.Linq;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>Find the game's loaded resources, which scripts cannot look up themselves.</summary>
public static class GameAssets
{
	public static T Get<T>( string path ) where T : Resource => ResourceLibrary.Get<T>( path );

	/// <summary>
	/// The game resources of a type, such as prefabs and sound events. It does not list materials, models, sound
	/// files or other resources the engine loads natively, even ones in use: find those files with
	/// FileSystem.Mounted.FindFile and load them by path.
	/// </summary>
	public static T[] All<T>() where T : Resource => ResourceLibrary.GetAll<T>().ToArray();
}
