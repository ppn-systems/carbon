// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>The pill that says a local world is paused (ADR-199): two bars and the words, centred.</summary>
internal sealed class PausedNoticeWidget
{
    public const float Height = 38f;
    public const float TopMargin = 8f;
    public const float Gap = 12f;

    private const float PaddingX = 22f;
    private const float BarWidth = 4f;
    private const float BarHeight = 14f;
    private const float BarGap = 4f;
    private const float GlyphWidth = (2f * BarWidth) + BarGap;
    private const float TextGap = 12f;
    private const float TextScale = 1.15f;

    /// <summary>Draws the pill.</summary>
    /// <param name="spriteBatch">The batch of the HUD, not begun.</param>
    /// <param name="resources">The HUD's skin and shapes.</param>
    /// <param name="font">The font of the words.</param>
    /// <param name="projection">Canvas units to the screen.</param>
    /// <param name="top">The middle of the pill's upper edge.</param>
    public void Draw(SpriteBatch spriteBatch, HudResourceSet resources, BitmapFont font, in Matrix4x4 projection, Vector2 top)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(font);
        string text = GameText.Get("hud.world_paused");
        float words = font.MeasureString(text, TextLayoutOptions.Default, TextScale).Width;
        float width = (PaddingX * 2f) + GlyphWidth + TextGap + words;
        RectangleF box = new(MathF.Floor(top.X - (width * 0.5f)), top.Y, MathF.Ceiling(width), Height);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: projection);
        resources.UiSkin.DrawInset(spriteBatch, box, UiPalette.WindowFill, UiPalette.BorderActive);
        spriteBatch.End();

        float barY = box.Y + MathF.Floor((Height - BarHeight) * 0.5f);
        resources.GeometryBatch.Begin(projection);
        resources.GeometryBatch.FillRectangle(new RectangleF(box.X + PaddingX, barY, BarWidth, BarHeight), UiPalette.TextWarm);
        resources.GeometryBatch.FillRectangle(
            new RectangleF(box.X + PaddingX + BarWidth + BarGap, barY, BarWidth, BarHeight), UiPalette.TextWarm);
        resources.GeometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: projection);
        float left = box.X + PaddingX + GlyphWidth + TextGap;
        RectangleF textBox = new(left, box.Y, box.Right - PaddingX - left, Height);
        UiText.DrawCenteredText(spriteBatch, font, text, in textBox, UiPalette.TextWarm, UiPalette.TextOutline, TextScale);
        spriteBatch.End();
    }
}
