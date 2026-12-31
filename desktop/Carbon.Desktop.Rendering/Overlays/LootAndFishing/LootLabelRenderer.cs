// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.Overlays.LootAndFishing;

/// <summary>
/// Paints the names over loot where <see cref="LootLabelLayout"/> put them: outlined text over a soft quad, in the colour
/// of its rarity.
/// </summary>
internal static class LootLabelRenderer
{
    private const byte LockedAlpha = 160;

    public static void DrawGeometry(GeometryBatch batch, LootLabelLayout names, GameFontSet fonts, IWorldInventoryView inventory)
    {
        Span<char> buffer = stackalloc char[128];
        foreach (ref readonly LootLine line in names.Lines)
        {
            if (!line.Shown)
            {
                continue;
            }

            ReadOnlySpan<char> label = TextOf(in line, names, inventory, fonts, buffer, out BitmapFont labelFont, out _);
            RectangleF quad = QuadOf(new Vector2(line.CentreX, line.Bottom), label, labelFont, names.Scale);
            NameplateStyle.DrawSoftQuad(batch, in quad, 1f, names.Scale);
        }
    }

    public static void DrawText(SpriteBatch spriteBatch, LootLabelLayout names, GameFontSet fonts, IWorldInventoryView inventory)
    {
        Span<char> buffer = stackalloc char[128];
        foreach (ref readonly LootLine line in names.Lines)
        {
            if (!line.Shown)
            {
                continue;
            }

            ReadOnlySpan<char> label = TextOf(in line, names, inventory, fonts, buffer, out BitmapFont labelFont, out ColorRgba color);
            TextMeasureOutcome size = labelFont.MeasureString(label, TextLayoutOptions.Default, 1f);
            Vector2 pos = names.Scale.Units(line.CentreX - (size.Width * names.Scale.Pixels * 0.5f), line.Bottom - names.Scale.Span(size.Height));
            spriteBatch.DrawOutlinedString(labelFont, label, pos, color, UiPalette.TextOutline, 1f);
        }
    }

    /// <summary>Gets the soft quad of a label whose foot is <paramref name="foot"/>: measured with the font the label is drawn in.</summary>
    internal static RectangleF QuadOf(Vector2 foot, ReadOnlySpan<char> label, BitmapFont labelFont, OverlayScale scale)
    {
        TextMeasureOutcome size = labelFont.MeasureString(label, TextLayoutOptions.Default, 1f);
        float width = scale.Span(size.Width);
        float height = scale.Span(size.Height);
        float pad = scale.Round(4f);
        return new RectangleF(MathF.Floor(foot.X - (width * 0.5f)) - pad, MathF.Floor(foot.Y - height), width + (pad * 2f), height);
    }

    /// <summary>Gets the colour of the name of a drop of <paramref name="rarity"/>.</summary>
    internal static ColorRgba ColorOf(ItemRarity rarity) => rarity == ItemRarity.Common ? UiPalette.TextPrimary : RarityPalette.Of(rarity);

    // The words, font and colour of one line.
    private static ReadOnlySpan<char> TextOf(
        in LootLine line,
        LootLabelLayout names,
        IWorldInventoryView inventory,
        GameFontSet fonts,
        Span<char> buffer,
        out BitmapFont labelFont,
        out ColorRgba color)
    {
        if (line.Source < 0)
        {
            labelFont = fonts.Ui;
            color = UiPalette.TextPrimary;
            return LootLabelText.More(line.More);
        }

        ref readonly RemoteEntityView r = ref names.DropOf(in line);
        labelFont = LootLabelText.FontOf(in r, fonts);
        color = ColorOf(LootDropRenderer.RarityOf(inventory.Items.Rules, in r));
        if (r.IsLootLocked)
        {
            color = color.WithAlpha(LockedAlpha);
        }

        return LootLabelText.Format(in r, buffer);
    }
}
