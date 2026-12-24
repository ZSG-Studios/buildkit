using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;
using Sandbox.UI;

namespace Buildkit.Extender;

/// <summary>
/// Small text cards stacked at the left of this player's screen, so addons do not draw over each other: a timer,
/// a score, what team you are on. Client side and local: the host decides nothing here. Call from the main thread.
/// </summary>
public static partial class HudCards
{
	public const int MaxPerAddon = 4;
	public const int MaxCards = 12;
	public const int MaxLength = 200;

	internal sealed record Card( string Id, string Text, int Order );

	private static readonly Dictionary<string, Card> _cards = new();

	// Replaceable so tests run without a screen.
	internal static Action Show = () =>
	{
		if ( !HostOptions.HudCards ) return;

		var scene = Game.ActiveScene;
		if ( !scene.IsValid() || scene.IsEditor || Application.IsDedicatedServer ) return;
		if ( scene.GetAllComponents<ExtenderHud>().Any() ) return;

		var host = new GameObject( true, "Extender HUD" );
		host.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		host.AddComponent<ScreenPanel>();
		host.AddComponent<ExtenderHud>();
	};

	// Set by Bridge/HudCardsLook.cs, which the offline tests leave out: true when the player's HUD is hidden.
	internal static Func<bool> Hidden = () => false;

	internal static int Version { get; private set; }

	/// <summary>
	/// Add the card "addon.name", or change its text. Lower order is higher up. Returns false when there is no
	/// room for another card. Setting it every frame is fine.
	/// </summary>
	public static bool Set( string id, string text, int order = 0 )
	{
		ExtenderIds.RequireId( id );
		if ( string.IsNullOrWhiteSpace( text ) )
		{
			Remove( id );
			return true;
		}

		if ( !_cards.TryGetValue( id, out var old ) )
		{
			var prefix = id[..(id.IndexOf( '.' ) + 1)];
			if ( _cards.Count >= MaxCards || _cards.Keys.Count( x => x.StartsWith( prefix, StringComparison.Ordinal ) ) >= MaxPerAddon )
				return false;
		}

		var card = new Card( id, text.Length > MaxLength ? text[..MaxLength] : text, order );

		if ( card != old )
		{
			_cards[id] = card;
			Version++;
		}

		Show();
		return true;
	}

	public static void Remove( string id )
	{
		ExtenderIds.RequireId( id );
		if ( _cards.Remove( id ) ) Version++;
	}

	/// <summary>Remove every card an addon has. Call it when your addon starts again or shuts down.</summary>
	public static void Off( string addon )
	{
		ExtenderIds.RequireAddon( addon );
		foreach ( var id in _cards.Keys.Where( x => x.StartsWith( addon + ".", StringComparison.Ordinal ) ).ToArray() ) Remove( id );
	}

	internal static IEnumerable<Card> Sorted() => _cards.Values.OrderBy( x => x.Order ).ThenBy( x => x.Id, StringComparer.Ordinal );
}

/// <summary>Draws the cards. It is made the first time a card is set, and goes with the scene.</summary>
internal sealed class ExtenderHud : PanelComponent
{
	private int _drawn = -1;
	private Panel _stack;

	protected override void OnUpdate()
	{
		if ( Panel is null ) return;
		if ( _stack.IsValid() ) _stack.Style.Display = HudCards.Hidden() ? DisplayMode.None : DisplayMode.Flex;
		if ( _drawn == HudCards.Version ) return;
		_drawn = HudCards.Version;

		if ( !_stack.IsValid() )
		{
			_stack = Panel.AddChild<Panel>();
			_stack.Style.Position = PositionMode.Absolute;
			_stack.Style.Left = Length.Pixels( 32 );
			_stack.Style.Top = Length.Percent( 30 );
			_stack.Style.MaxWidth = Length.Pixels( 360 );
			// Twelve long cards are taller than the screen, so they stop above the health panel.
			_stack.Style.MaxHeight = Length.Percent( 55 );
			_stack.Style.Overflow = OverflowMode.Hidden;
			_stack.Style.FlexDirection = FlexDirection.Column;
			_stack.Style.RowGap = Length.Pixels( 8 );
		}

		_stack.DeleteChildren( true );

		foreach ( var card in HudCards.Sorted() )
		{
			var label = _stack.AddChild<Label>();

			// Set, not parsed: a "#" at the start would otherwise be read as a language key.
			label.Tokenize = false;
			label.Text = card.Text;
			// The look of Sandbox's notices (UI/Notices/NoticePanel.cs.scss).
			label.Style.BackgroundColor = new Color( 0.055f, 0.8f );
			label.Style.FontColor = new Color( 0.9f, 0.9f, 0.9f );
			label.Style.FontFamily = "Inter";
			label.Style.FontWeight = 600;
			label.Style.FontSize = Length.Pixels( 16 );
			label.Style.BorderTopLeftRadius = label.Style.BorderTopRightRadius = Length.Pixels( 8 );
			label.Style.BorderBottomLeftRadius = label.Style.BorderBottomRightRadius = Length.Pixels( 8 );
			label.Style.PaddingTop = label.Style.PaddingBottom = Length.Pixels( 14 );
			label.Style.PaddingLeft = label.Style.PaddingRight = Length.Pixels( 20 );
			label.Style.FlexShrink = 0;
		}
	}
}
