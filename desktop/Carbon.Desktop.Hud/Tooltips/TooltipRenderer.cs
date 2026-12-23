// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Tooltips;

/// <summary>
/// The one tooltip look of the HUD: a dark panel with a coloured accent bar and border (the item's rarity colour, or
/// the plain frame), and lines of text wrapped inside it, anchored to the hovered rectangle
/// (<see cref="TooltipPlacement"/>). The item, skill,
/// status and trade tooltips share it so they read as one family. Draws in two passes, like the widgets: the panel in
/// the geometry batch, then the text in the sprite batch.
/// </summary>
internal static class TooltipRenderer
{
    /// <summary>Gets the tooltip rectangle for <paramref name="lines"/> beside the hovered <paramref name="anchor"/>.</summary>
    /// <param name="lines">The tooltip lines.</param>
    /// <param name="fonts">The HUD fonts.</param>
    /// <param name="anchor">The hovered rectangle.</param>
    /// <param name="window">The window the anchor is in.</param>
    /// <param name="viewportWidth">Canvas width.</param>
    /// <param name="viewportHeight">Canvas height.</param>
    /// <param name="scale">Layout scale of the window the tooltip belongs to.</param>
    /// <param name="textScale">Text scale of that window.</param>
    /// <param name="keepClear">Something else that must stay visible; empty when there is none.</param>
    /// <returns>The tooltip bounds.</returns>
    public static RectangleF Place(IReadOnlyList<ItemTooltipLine> lines, GameFontSet fonts, in RectangleF anchor, in RectangleF window, int viewportWidth, int viewportHeight, float scale = 1f, float textScale = 1f, in RectangleF keepClear = default)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(fonts);
        float padX = MathF.Round(10f * scale);
        float maxLineW = 0f;
        for (int i = 0; i < lines.Count; i++)
        {
            BitmapFont lineFont = fonts.Resolve(lines[i].FontRole);
            maxLineW = MathF.Max(maxLineW, lineFont.MeasureString(lines[i].Text, TextLayoutOptions.Default, textScale).Width);
        }

        float tipW = Math.Clamp(MathF.Ceiling(maxLineW + (padX * 2f) + (4f * scale)), MathF.Round(300f * scale * textScale), MathF.Round(420f * scale * textScale));
        float innerW = tipW - (padX * 2f);
        float minLineH = LineHeight(scale, textScale);
        float contentH = 0f;
        for (int i = 0; i < lines.Count; i++)
        {
            BitmapFont lineFont = fonts.Resolve(lines[i].FontRole);
            float measuredH = lineFont.MeasureString(lines[i].Text, innerW, wordWrap: true, textScale).Height + MathF.Round(4f * scale);
            contentH += MathF.Max(minLineH, measuredH);
        }

        float tipH = MathF.Round(18f * scale) + MathF.Max(minLineH, contentH);
        return TooltipPlacement.Place(new Vector2(tipW, tipH), in anchor, in window, viewportWidth, viewportHeight, in keepClear);
    }

    /// <summary>Draws the panel: the window fill, a top accent bar and a border in <paramref name="frame"/>.</summary>
    /// <param name="batch">The HUD geometry batch.</param>
    /// <param name="tip">The tooltip bounds.</param>
    /// <param name="frame">The accent and border colour (a rarity colour, or <see cref="UiPalette.BorderOuter"/>).</param>
    /// <param name="scale">Layout scale.</param>
    public static void DrawPanel(GeometryBatch batch, in RectangleF tip, ColorRgba frame, float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(batch);
        batch.FillRectangle(tip, UiPalette.WindowFill);
        batch.FillRectangle(new RectangleF(tip.X, tip.Y, tip.Width, MathF.Max(2f, MathF.Round(3f * scale))), frame);
        batch.DrawRectangle(tip, frame, 1.5f);
    }

    /// <summary>Draws the lines inside <paramref name="tip"/>, each wrapped to its width.</summary>
    /// <param name="spriteBatch">The HUD sprite batch.</param>
    /// <param name="fonts">The HUD fonts.</param>
    /// <param name="lines">The tooltip lines.</param>
    /// <param name="tip">The tooltip bounds (from <see cref="Place"/>).</param>
    /// <param name="scale">Layout scale.</param>
    /// <param name="textScale">Text scale.</param>
    public static void DrawLines(SpriteBatch spriteBatch, GameFontSet fonts, IReadOnlyList<ItemTooltipLine> lines, in RectangleF tip, float scale = 1f, float textScale = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(lines);
        float padX = MathF.Round(10f * scale);
        float minLineH = LineHeight(scale, textScale);
        float innerW = tip.Width - (padX * 2f);
        TextLayoutOptions wrap = new(innerW, wordWrap: true);
        float y = tip.Y + MathF.Round(9f * scale);
        for (int i = 0; i < lines.Count; i++)
        {
            BitmapFont lineFont = fonts.Resolve(lines[i].FontRole);
            spriteBatch.DrawOutlinedString(lineFont, lines[i].Text, new Vector2(tip.X + padX, y), in wrap, lines[i].Color, UiPalette.TextOutline, 1, textScale);
            if (i + 1 < lines.Count)
            {
                float measuredH = lineFont.MeasureString(lines[i].Text, innerW, wordWrap: true, textScale).Height + MathF.Round(4f * scale);
                y += MathF.Max(minLineH, measuredH);
            }
        }
    }

    private static float LineHeight(float scale, float textScale) => MathF.Round(23f * scale * textScale);
}
