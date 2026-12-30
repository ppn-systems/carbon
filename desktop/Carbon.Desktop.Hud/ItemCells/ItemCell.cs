// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.ItemCells;

/// <summary>
/// The only way to draw an item in a box: a skin pass for the box and its marks, a geometry pass for the icon and a text
/// pass for the amount, the +N, the key and the star. Every mark has its own place, so a cell shows them all at once.
/// </summary>
internal static class ItemCell
{
    public const float Small = 36f;
    public const float Medium = 44f;
    public const float Large = 56f;
    public const float Gap = 4f;

    public const float IconCenterShare = 0.44f;
    public const float RarityHeight = 3f;
    public const float AsideWidth = 3f;
    public const float RingWidth = 2f;
    public const float WearHeight = 2f;
    public const float WearAboveFoot = 5f;
    public const float TextAboveFoot = 7f;

    private const float TextInset = 4f;
    private const byte RefusedAlpha = 90;

    private static readonly ColorRgba s_filled = new(255, 255, 255, 20);
    private static readonly ColorRgba s_empty = new(255, 255, 255, 12);
    private static readonly ColorRgba s_emptyRing = new(255, 255, 255, 32);

    public static float Side(ItemCellSize size) => size switch
    {
        ItemCellSize.Small => Small,
        ItemCellSize.Medium => Medium,
        ItemCellSize.Large or _ => Large,
    };

    /// <summary>Gets the icon's side in a cell of <paramref name="side"/>: 28, 34 or 44 units in the three sizes.</summary>
    public static float IconSide(float side) =>
        side >= Large ? 44f : side >= Medium ? 34f : side >= Small ? 28f : MathF.Round(side * 0.78f);

    public static Vector2 IconCenter(in RectangleF cell) => new(cell.X + (cell.Width * 0.5f), cell.Y + (cell.Height * IconCenterShare));

    /// <summary>Gets where the wear bar goes.</summary>
    public static RectangleF WearRect(in RectangleF cell)
    {
        float inset = MathF.Max(6f, MathF.Round(cell.Width * 0.14f));
        return new RectangleF(cell.X + inset, cell.Bottom - WearAboveFoot - WearHeight, cell.Width - (inset * 2f), WearHeight);
    }

    /// <summary>Gets the ring of a chosen cell: inside the edge, clear of the rarity bar and the set-aside bar.</summary>
    public static RectangleF RingRect(in RectangleF cell, in ItemCellState state)
    {
        float left = state.SetAside ? AsideWidth : 0f;
        float foot = state.Rarity.A > 0 ? RarityHeight : 0f;
        return new RectangleF(cell.X + left, cell.Y, cell.Width - left, cell.Height - foot);
    }

    /// <summary>Draws the box and the marks that are flat shapes, in a skin pass.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF cell, in ItemCellState state)
    {
        ArgumentNullException.ThrowIfNull(skin);
        if (state.Locked)
        {
            skin.DrawFill(spriteBatch, in cell, UiPalette.CellVeil);
            return;
        }

        skin.DrawFill(spriteBatch, in cell, state.Empty ? s_empty : s_filled);
        if (state.Empty)
        {
            skin.DrawRing(spriteBatch, in cell, 1f, s_emptyRing);
        }

        DrawMarks(spriteBatch, skin, in cell, in state);
    }

    /// <summary>Draws the marks alone, over a ground a window draws itself.</summary>
    public static void DrawMarks(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF cell, in ItemCellState state)
    {
        ArgumentNullException.ThrowIfNull(skin);
        if (state.Rarity.A > 0)
        {
            skin.DrawEdge(spriteBatch, in cell, UiSide.Bottom, RarityHeight, state.Rarity);
        }

        if (state.SetAside)
        {
            float foot = state.Rarity.A > 0 ? RarityHeight : 0f;
            skin.DrawEdge(spriteBatch, new RectangleF(cell.X, cell.Y, cell.Width, cell.Height - foot), UiSide.Left, AsideWidth, UiPalette.ReservedMark);
        }

        if (state.Wear is { } wear)
        {
            RectangleF bar = WearRect(in cell);
            // A dark rim above and beside the track, so a nearly broken piece shows its short bar on any icon. None below:
            // the ring of a chosen cell with a rarity bar starts there.
            skin.DrawFill(spriteBatch, new RectangleF(bar.X - 1f, bar.Y - 1f, bar.Width + 2f, bar.Height + 1f), UiPalette.BarRim);
            UiGauge.Draw(spriteBatch, skin, in bar, wear.Share, wear.Color);
        }

        if (state.Chosen)
        {
            skin.DrawRing(spriteBatch, RingRect(in cell, in state), RingWidth, UiPalette.Ember);
        }

        if (state.Hover)
        {
            // One unit further out than the cell, so no bar or ring is under them.
            UiBrackets.Draw(spriteBatch, skin, new RectangleF(cell.X - 1f, cell.Y - 1f, cell.Width + 2f, cell.Height + 2f), UiPalette.HoverBracket);
        }
    }

    /// <summary>Draws the item, or the padlock of a locked room, in a geometry pass.</summary>
    public static void DrawIcon(
        GeometryBatch batch,
        IVectorArtLibrary? art,
        in RectangleF cell,
        in ItemCellState state,
        float time,
        GraphicsQuality quality,
        float iconScale = 1f)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (state.Locked)
        {
            float side = MathF.Round(cell.Width * 0.4f);
            UiGlyphs.DrawLocked(batch, new RectangleF(cell.X + ((cell.Width - side) * 0.5f), cell.Y + ((cell.Height - side) * 0.5f), side, side));
            return;
        }

        if (!state.Empty && art is not null && art.TryGetItem(state.ItemId, out CompiledItemVectorArt? item))
        {
            InterfaceArt.Gear(
                batch, item, IconCenter(in cell), IconSide(cell.Width) * iconScale, state.Level, state.Glow, time, quality, state.Refused ? RefusedAlpha : (byte)255);
        }
    }

    /// <summary>Draws the amount or +N, the key and the favourite star, in a text pass.</summary>
    public static void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        in RectangleF cell,
        in ItemCellState state,
        string? key = null,
        ColorRgba keyColor = default)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        if (state.Locked)
        {
            return;
        }

        BitmapFont font = fonts.NumericCaption;
        if (key is not null)
        {
            spriteBatch.DrawOutlinedString(font, key, new Vector2(cell.X + 5f, cell.Y + 4f), keyColor.A > 0 ? keyColor : UiPalette.KeyHintText, UiPalette.TextOutline, 1f);
        }

        if (state.Empty)
        {
            return;
        }

        if (state.Favorite)
        {
            UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.Star, new Vector2(cell.Right - 9f, cell.Y + 9f), UiPalette.TextWarm);
        }

        Span<char> text = stackalloc char[NumberText.MaxLength + 1];
        int length = 0;
        ColorRgba color = UiPalette.TextPrimary;
        if (state.Level > 0)
        {
            text[0] = '+';
            int digits = GameText.Numbers.Quantity(state.Level, text[1..]);
            length = digits + 1;
            color = EnhancementTierStyles.Get(state.Level).Accent;
        }
        else if (state.Amount > 1)
        {
            length = GameText.Numbers.Quantity(state.Amount, text);
        }

        if (length == 0)
        {
            return;
        }

        float width = font.MeasureString(text[..length], TextLayoutOptions.Default, 1f).Width;
        Vector2 at = new(MathF.Floor(cell.Right - width - TextInset), MathF.Floor(cell.Bottom - TextAboveFoot - font.LineHeight + 2f));
        spriteBatch.DrawOutlinedString(font, text[..length], at, color, UiPalette.TextOutline, 1f);
    }
}
