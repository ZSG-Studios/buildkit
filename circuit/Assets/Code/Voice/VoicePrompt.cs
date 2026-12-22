using System;
using Sandbox;
using Sandbox.UI;

namespace Buildkit.Circuit.Voice;

/// <summary>Local, game-owned prompt. The existing Circuit HUD owns active Stop and Revoke.</summary>
internal sealed class VoicePrompt
{
	readonly Panel root;
	Panel overlay, card;
	Guid ticket;
	int answer;
	double shown;

	internal VoicePrompt( Panel hud ) => root = hud;

	internal int Poll( Guid id, Guid device, string grammar )
	{
		if ( !root.IsValid() || !root.IsVisible ) return -1;
		if ( id == ticket ) return card.IsValid() && card.IsVisible ? answer : -1;
		if ( ticket != Guid.Empty ) return -1;
		ticket = id;
		answer = 0;
		shown = RealTime.NowDouble;
		overlay = root.AddChild<Panel>();
		overlay.Style.Position = PositionMode.Absolute;
		overlay.Style.Top = overlay.Style.Bottom = overlay.Style.Left = overlay.Style.Right = 0;
		overlay.Style.JustifyContent = Justify.Center;
		overlay.Style.AlignItems = Align.Center;
		overlay.Style.BackgroundColor = new Color( 0, 0, 0, 0.55f );
		overlay.Style.PointerEvents = PointerEvents.All;
		overlay.Style.ZIndex = 10000;
		card = overlay.AddChild<Panel>();
		card.Style.Width = Length.Percent( 92 );
		card.Style.MaxWidth = 460;
		card.Style.MaxHeight = Length.Percent( 94 );
		card.Style.OverflowY = OverflowMode.Scroll;
		card.Style.Padding = 22;
		card.Style.FlexDirection = FlexDirection.Column;
		card.Style.BackgroundColor = new Color( 0.055f, 0.075f, 0.10f, 0.99f );
		card.Style.PointerEvents = PointerEvents.All;
		bool record = grammar.Length == 0;
		Line( "CIRCUIT   /   " + device.ToString( "N" )[..8], 14, Color.Cyan );
		Line( record ? "Record your voice?" : "Listen for one command?", 24, Color.White );
		Line( record
			? "Hold push-to-talk after approval. Normal voice chat still reaches other players. Up to 5 seconds of audio goes to the host for private replay and expires within 60 seconds."
			: "Use your default microphone for up to 5 seconds. Only a matched command number goes to the host. No transcript is saved.", 16, Color.White );
		if ( !record ) Line( string.Join( "  /  ", grammar.Split( ',' ) ), 16, Color.Cyan );
		Option( "Decline", -1, id );
		Option( record ? "Allow one recording" : "Allow one command", 1, id );
		return 0;
	}

	Label Line( string text, int size, Color color )
	{
		var label = card.AddChild<Label>();
		label.Text = text;
		label.Style.FontColor = color;
		label.Style.FlexShrink = 0;
		label.Style.WordBreak = WordBreak.BreakAll;
		label.Style.FontSize = size;
		label.Style.WhiteSpace = WhiteSpace.Normal;
		label.Style.MarginBottom = 10;
		return label;
	}

	void Option( string text, int value, Guid id )
	{
		var button = Line( text, 17, Color.White );
		button.Style.BackgroundColor = value > 0 ? new Color( 0.02f, 0.36f, 0.35f ) : new Color( 0.18f, 0.22f, 0.26f );
		button.Style.Padding = 10;
		button.Style.Cursor = "pointer";
		button.Style.PointerEvents = PointerEvents.All;
		bool armed = false;
		button.AddEventListener( "onmousedown", () =>
		{
			armed = Mouse.Active && button.HasHovered && RealTime.NowDouble - shown >= 0.35;
		} );
		button.AddEventListener( "onclick", () =>
		{
			if ( ticket == id && answer == 0 && button.IsVisible && (value < 0 || (armed && Mouse.Active && button.HasHovered)) )
				answer = value;
			armed = false;
		} );
	}

	internal void Dismiss( Guid id )
	{
		if ( ticket != id ) return;
		ticket = Guid.Empty;
		if ( overlay.IsValid() ) overlay.Delete( true );
		overlay = null;
		card = null;
	}
}
