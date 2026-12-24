using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;
using Sandbox.UI;

namespace Buildkit.Extender;

/// <summary>Which menu a page goes in.</summary>
public enum MenuPlace
{
	/// <summary>A tab of the spawn menu.</summary>
	Spawn,
	/// <summary>A tab of the menu on the right.</summary>
	Tools,
	/// <summary>A page in the Utilities list.</summary>
	Utility
}

/// <summary>
/// Pages in Sandbox's menus that belong to an addon: <see cref="Addons.Release"/> and <see cref="Remove"/> take them
/// away. The id is "addon.name". Call it on the client; a page shows things and sends requests the host checks.
/// </summary>
public static class MenuPages
{
	public const int MaxPerAddon = 8;

	internal sealed class Page
	{
		public string Id;
		public MenuPlace Place;
		public string Title;
		public string Icon;
		public Func<Panel> Create;

		// A page that throws shows empty; the menu keeps working.
		public Panel Build()
		{
			try
			{
				return Create();
			}
			catch ( Exception e )
			{
				ExtenderLog.Warn( $"Menu page '{Id}' failed: {e.Message}" );
				return null;
			}
		}
	}

	internal static readonly List<Page> All = new();

	/// <summary>Add a page, or replace the one with this id. False when the addon has too many.</summary>
	public static bool Set( string id, MenuPlace place, string title, string icon, Func<Panel> create )
	{
		ExtenderIds.RequireId( id );
		if ( create is null ) throw new ArgumentNullException( nameof( create ) );

		if ( !HostOptions.MenuPages ) return false;

		var addon = id.Split( '.' )[0];
		if ( All.Count( x => x.Id != id && x.Id.Split( '.' )[0] == addon ) >= MaxPerAddon ) return false;

		All.RemoveAll( x => x.Id == id );
		All.Add( new Page { Id = id, Place = place, Title = title is { Length: > 32 } ? title[..32] : title, Icon = icon, Create = create } );
		SpawnFilter.Revision++;
		return true;
	}

	public static void Remove( string id )
	{
		if ( All.RemoveAll( x => x.Id == id ) > 0 ) SpawnFilter.Revision++;
	}

	internal static void Off( string addon )
	{
		if ( All.RemoveAll( x => x.Id == addon || x.Id.StartsWith( addon + ".", StringComparison.Ordinal ) ) > 0 ) SpawnFilter.Revision++;
	}
}

/// <summary>The body of a tab an addon added.</summary>
internal sealed class ExtenderMenuPage : Panel
{
	internal MenuPages.Page Source;
}

/// <summary>An addon's page in the Utilities list. The list builds it from <see cref="MenuPages"/>, never by type.</summary>
internal sealed class ExtenderUtilityPage : UtilityPage
{
	public override bool IsPageVisible() => false;
}

/// <summary>What the patched menus call. With no page and no rule it changes nothing.</summary>
internal static class ExtenderMenus
{
	private const string Hidden = "extender-hidden";

	internal static void Update( TabPanel tabs, MenuPlace place )
	{
		Sandbox.SpawnMenuTabs.Refresh( tabs );
		if ( !tabs.IsValid() || tabs.TabBar.Tabs.Count == 0 ) return;
		if ( place == MenuPlace.Tools ) RopeSwatches.Place( tabs );

		foreach ( var tab in tabs.TabBar.Tabs.ToArray() )
		{
			if ( tab.UserData is ExtenderMenuPage gone && !MenuPages.All.Contains( gone.Source ) )
				tabs.TabBar.RemoveTab( tab );
		}

		foreach ( var page in MenuPages.All.ToArray() )
		{
			if ( page.Place != place || tabs.TabBar.Tabs.Any( x => x.UserData is ExtenderMenuPage mine && mine.Source == page ) ) continue;

			var body = new ExtenderMenuPage { Source = page };
			page.Build()?.Parent = body;
			var added = tabs.AddTab( page.Title, body, page.Icon );
			added.UserData = body;
			added.Tooltip = page.Title;

			// Before the buttons that share the bar.
			if ( tabs.TabBar.Children.FirstOrDefault( x => x is not Tab ) is { } button )
				tabs.TabBar.SetChildIndex( added, button.SiblingIndex );
		}

		foreach ( var tab in tabs.TabBar.Tabs )
		{
			if ( tab.UserData is not Panel body || body is ExtenderMenuPage ) continue;

			if ( SpawnFilter.Hides( "tab", body.GetType().Name ) )
			{
				tab.SetClass( Hidden, true );
				tab.Style.Display = DisplayMode.None;
			}
			else if ( tab.HasClass( Hidden ) )
			{
				tab.SetClass( Hidden, false );
				tab.Style.Display = null;
			}
		}

		if ( tabs.TabBar.SelectedTab is { } selected && selected.HasClass( Hidden )
			&& tabs.TabBar.Tabs.FirstOrDefault( x => !x.HasClass( Hidden ) ) is { } other )
		{
			tabs.TabBar.SelectTab( other );
		}
	}
}
