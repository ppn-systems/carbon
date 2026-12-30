// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.ItemCells;

/// <summary>A list row of an item: a Small cell, its name and a second line, or a compact row with a small icon.</summary>
internal static class ItemRow
{
    public const float Height = 44f;
    public const float Pitch = 46f;
    public const float CompactHeight = 24f;
    public const float CompactPitch = 26f;

    private const float CompactIcon = 20f;
    private const float Inset = 4f;

    public static RectangleF CellRect(in RectangleF row) =>
        new(row.X + Inset, row.Y + MathF.Floor((row.Height - ItemCell.Small) * 0.5f), ItemCell.Small, ItemCell.Small);

    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF row, in ItemCellState item, bool hover, bool chosen)
    {
        UiRow.Draw(spriteBatch, skin, in row, hover, chosen);
        if (row.Height >= Height)
        {
            ItemCell.Draw(spriteBatch, skin, CellRect(in row), in item);
        }
    }

    public static void DrawIcon(GeometryBatch batch, IVectorArtLibrary? art, in RectangleF row, in ItemCellState item, float time, GraphicsQuality quality)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (row.Height >= Height)
        {
            ItemCell.DrawIcon(batch, art, CellRect(in row), in item, time, quality);
        }
        else if (!item.Empty && art is not null && art.TryGetItem(item.ItemId, out CompiledItemVectorArt? icon))
        {
            InterfaceArt.Gear(batch, icon, new Vector2(row.X + Inset + (CompactIcon * 0.5f), row.Y + (row.Height * 0.5f)), CompactIcon, item.Level, item.Glow, time, quality);
        }
    }

    /// <summary>Draws the name in its rarity colour and the muted second line, cut at <paramref name="right"/> units from the row's end.</summary>
    /// <remarks>
    /// A row whose second line ends in pictures of its own passes their room as <paramref name="secondRight"/>.
    /// A cell's numbers have a font of their own, so a list writes them all first and passes <paramref name="cellText"/>
    /// as <see langword="false"/> here: taking turns row by row costs two draws a row.
    /// </remarks>
    public static void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        in RectangleF row,
        in ItemCellState item,
        ReadOnlySpan<char> name,
        ReadOnlySpan<char> second,
        float right = 0f,
        bool cellText = true,
        float secondRight = 0f)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        bool tall = row.Height >= Height;
        if (tall && cellText)
        {
            ItemCell.DrawText(spriteBatch, skin, fonts, CellRect(in row), in item);
        }

        float left = row.X + Inset + (tall ? ItemCell.Small : CompactIcon) + UiMetrics.Space2;
        float width = row.Right - right - Inset - left;
        ColorRgba color = item.Rarity.A > 0 ? item.Rarity : UiPalette.TextPrimary;
        float nameY = tall && !second.IsEmpty ? row.Y + 6f : MathF.Floor(row.Y + ((row.Height - (fonts.Ui.LineHeight * UiMetrics.BodyScale)) * 0.5f));
        UiText.DrawTruncatedOutlinedString(spriteBatch, fonts.Ui, name, new Vector2(left, nameY), width, color, UiPalette.TextOutline, UiMetrics.BodyScale);
        if (tall && !second.IsEmpty)
        {
            UiText.DrawTruncatedOutlinedString(
                spriteBatch, fonts.Ui, second, new Vector2(left, row.Y + 24f), width - MathF.Max(0f, secondRight - right),
                UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }
    }
}
