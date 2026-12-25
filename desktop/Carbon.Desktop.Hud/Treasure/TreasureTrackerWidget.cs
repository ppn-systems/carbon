// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Treasure;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Treasure;

/// <summary>
/// The running treasure hunt in the right-hand column (ADR-088): what the server last said, with Dig and Give up.
/// </summary>
public sealed class TreasureTrackerWidget
{
    /// <summary>Card height.</summary>
    public const float Height = 78f;

    private const float Width = HudColumnLayout.ColumnWidth;
    private const float ButtonHeight = 24f;

    private readonly CachedText _title = new();
    private readonly CachedText _status = new();
    private readonly CachedText _dig = new();
    private readonly CachedText _giveUp = new();

    /// <summary>Gets the card.</summary>
    public static RectangleF Rect(int viewportWidth, float top) => HudColumnLayout.GetCardRect(viewportWidth, top, Height);

    /// <summary>Whether <paramref name="point"/> is on the card, which is drawn while a hunt is shown.</summary>
    internal static bool Covers(in TreasureView hunt, int viewportWidth, float top, Vector2 point) =>
        hunt.IsShown && Rect(viewportWidth, top).Contains(point);

    /// <summary>Gets the Dig button.</summary>
    public static RectangleF DigRect(int viewportWidth, float top)
    {
        RectangleF card = Rect(viewportWidth, top);
        return new RectangleF(card.X + 8f, card.Bottom - ButtonHeight - 7f, (Width - 24f) / 2f, ButtonHeight);
    }

    /// <summary>Gets the Give up button.</summary>
    public static RectangleF GiveUpRect(int viewportWidth, float top)
    {
        RectangleF dig = DigRect(viewportWidth, top);
        return dig with { X = dig.Right + 8f };
    }

    /// <summary>Draws the card and its buttons.</summary>
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in TreasureView hunt, int viewportWidth, float top, Vector2? mouse, bool confirmingGiveUp)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(skin);
        RectangleF card = Rect(viewportWidth, top);
        HudPlate.Draw(spriteBatch, skin, in card, edge: HudCardColors.Brass);
        if (!hunt.IsHunting)
        {
            return;
        }

        RectangleF dig = DigRect(viewportWidth, top);
        RectangleF giveUp = GiveUpRect(viewportWidth, top);
        bool digging = hunt.Event == TreasureEvent.Digging;
        ColorRgba digFill = digging ? UiPalette.SlotFill : mouse is { } over && dig.Contains(over) ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill;
        skin.DrawButton(spriteBatch, in dig, digFill, digging ? UiPalette.BorderSubtle : UiPalette.ConfirmBorder);
        ColorRgba giveUpFill = confirmingGiveUp || (mouse is { } at && giveUp.Contains(at)) ? UiPalette.DangerFill : UiPalette.SlotFill;
        skin.DrawButton(spriteBatch, in giveUp, giveUpFill, UiPalette.DangerBorder);
    }

    /// <summary>Draws the title, the last answer and the button labels.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in TreasureView hunt, int viewportWidth, float top, bool confirmingGiveUp)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        RectangleF card = Rect(viewportWidth, top);
        spriteBatch.DrawOutlinedString(font, _title.Format("treasure.title"), new Vector2(card.X + 10f, card.Y + 6f), UiPalette.TextWarm, UiPalette.TextOutline, 1, 0.9f);
        if (KeyOf(hunt.Event) is string key)
        {
            spriteBatch.DrawOutlinedString(font, _status.Format(key), new Vector2(card.X + 10f, card.Y + 26f), UiPalette.TextPrimary, UiPalette.TextOutline, 1, 0.82f);
        }

        if (!hunt.IsHunting)
        {
            return;
        }

        DrawCentred(spriteBatch, font, _dig.Format("treasure.dig"), DigRect(viewportWidth, top));
        DrawCentred(spriteBatch, font, _giveUp.Format(confirmingGiveUp ? "treasure.give_up_confirm" : "treasure.give_up"), GiveUpRect(viewportWidth, top));
    }

    private static string? KeyOf(TreasureEvent happened) => happened switch
    {
        TreasureEvent.Searching => "treasure.searching",
        TreasureEvent.Circle => "treasure.circle",
        TreasureEvent.Digging => "treasure.digging",
        TreasureEvent.DigCancelled => "treasure.cancelled",
        TreasureEvent.Far => "treasure.far",
        TreasureEvent.Near => "treasure.near",
        TreasureEvent.VeryNear => "treasure.very_near",
        TreasureEvent.Guarded => "treasure.guarded",
        TreasureEvent.GuardsGone => "treasure.guards_gone",
        TreasureEvent.None or TreasureEvent.Found or TreasureEvent.Abandoned or TreasureEvent.NoSite or _ => null,
    };

    private static void DrawCentred(SpriteBatch spriteBatch, BitmapFont font, string text, in RectangleF box)
    {
        float width = font.MeasureString(text, TextLayoutOptions.Default, 0.8f).Width;
        float scale = width > box.Width - 6f ? 0.8f * (box.Width - 6f) / width : 0.8f;
        float drawn = font.MeasureString(text, TextLayoutOptions.Default, scale).Width;
        spriteBatch.DrawOutlinedString(font, text, new Vector2(box.X + ((box.Width - drawn) / 2f), box.Y + 4f), UiPalette.TextPrimary, UiPalette.TextOutline, 1, scale);
    }
}
