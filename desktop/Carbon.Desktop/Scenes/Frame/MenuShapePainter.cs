// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Frame;

/// <summary>Draws what a <see cref="MenuShape"/> is made of: the bands or the veil, the window, its heading.</summary>
internal static class MenuShapePainter
{
    private const float BandRuleWidth = 160f;
    private const float BandRuleY = 50f;

    /// <summary>
    /// Draws the bands or the veil, in window pixels, into the batch the backdrop left open, and closes it. A shape
    /// without ground has had it closed already.
    /// </summary>
    public static void DrawGround(GeometryBatch geometry, in MenuShape shape, int width, int height, int canvasHeight, float uiScale)
    {
        if (!shape.HasGround)
        {
            return;
        }

        if (shape.Kind == MenuShapeKind.Bands)
        {
            float top = shape.BandTop * uiScale;
            float bottom = shape.BandBottom(canvasHeight) * uiScale;
            float divider = MathF.Max(1f, uiScale);
            geometry.FillRectangle(new RectangleF(0f, 0f, width, top), new ColorRgba(6, 10, 18, 128));
            geometry.FillRectangle(new RectangleF(0f, top, width, MathF.Max(0f, bottom - top)), new ColorRgba(8, 12, 20, 192));
            geometry.FillRectangle(new RectangleF(0f, bottom, width, MathF.Max(0f, height - bottom)), new ColorRgba(6, 10, 18, 138));
            geometry.FillRectangle(new RectangleF(0f, top, width, divider), MenuPalette.Divider);
            geometry.FillRectangle(new RectangleF(0f, bottom - divider, width, divider), MenuPalette.Divider);
        }
        else
        {
            geometry.FillRectangle(new RectangleF(0f, 0f, width, height), shape.Veil);
        }

        geometry.End();
    }

    /// <summary>Draws the window of a card.</summary>
    public static void DrawWindow(SpriteBatch spriteBatch, NineSliceUiSkin skin, in MenuShape shape, in RectangleF card)
    {
        if (shape.Kind == MenuShapeKind.Card)
        {
            UiWindowFrame.DrawDialog(spriteBatch, skin, in card);
        }
    }

    /// <summary>Draws the line under the heading: across the card, or a short one in the middle of the top band.</summary>
    public static void DrawHeadingRule(GeometryBatch geometry, in MenuShape shape, in RectangleF card, int canvasWidth)
    {
        if (shape.Kind == MenuShapeKind.Bands)
        {
            float left = MathF.Floor((canvasWidth - BandRuleWidth) * 0.5f);
            geometry.FillRectangle(new RectangleF(left, BandRuleY, BandRuleWidth, 1f), MenuPalette.Divider);
            MenuIcons.DrawDiamond(geometry, new Vector2(left + (BandRuleWidth * 0.5f), BandRuleY + 0.5f), 4f, UiPalette.BorderActive);
            return;
        }

        float dividerY = card.Y + 54f;
        geometry.FillRectangle(new RectangleF(card.X + 28f, dividerY, card.Width - 56f, 1f), MenuPalette.Divider);
        MenuIcons.DrawDiamond(geometry, new Vector2(card.X + (card.Width * 0.5f), dividerY + 0.5f), 4f, UiPalette.BorderActive);
    }

    /// <summary>
    /// Draws the heading: across the top band in <paramref name="bandFont"/>, or at the head of the card in
    /// <paramref name="font"/>. Both at the size they were baked, so the strokes are sharp.
    /// </summary>
    public static void DrawHeading(
        SpriteBatch spriteBatch, BitmapFont font, BitmapFont bandFont, string heading, in MenuShape shape, in RectangleF card, int canvasWidth)
    {
        if (shape.Kind == MenuShapeKind.Bands)
        {
            RectangleF box = new(0f, 14f, canvasWidth, 34f);
            UiText.DrawCenteredText(spriteBatch, bandFont, heading, in box, UiPalette.TextWarm, UiPalette.TextOutline, 1f);
            return;
        }

        TextMeasureOutcome measured = font.MeasureString(heading, TextLayoutOptions.Default, 1f);
        Vector2 at = new(MathF.Floor(card.X + ((card.Width - measured.Width) * 0.5f)), card.Y + 26f);
        spriteBatch.DrawOutlinedString(font, heading, at, UiPalette.TextWarm, UiPalette.TextOutline, 1f);
    }

    /// <summary>
    /// Draws a body-coloured veil over the inside of a card, which fades as its contents rise out of it
    /// (<paramref name="strength"/> 1 to 0).
    /// </summary>
    public static void DrawRise(GeometryBatch geometry, in Matrix4x4 panel, in MenuShape shape, in RectangleF card, float strength)
    {
        if (shape.Kind != MenuShapeKind.Card || strength <= 0.01f)
        {
            return;
        }

        geometry.Begin(panel);
        RectangleF inner = new(card.X + 4f, card.Y + 4f, card.Width - 8f, card.Height - 8f);
        geometry.FillRectangle(in inner, UiPalette.GlassWindow.WithAlpha(255).WithAlphaFactor(strength));
        geometry.End();
    }
}
