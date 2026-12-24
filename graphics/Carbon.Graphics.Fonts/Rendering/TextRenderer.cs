// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;

namespace Carbon.Graphics.Fonts.Rendering;

/// <summary>
/// Provides extension methods on <see cref="SpriteBatch"/> for high-throughput, zero-allocation text rendering.
/// Includes support for solid outlines and drop shadows for 2.5D MMORPG nameplates and floating combat numbers.
/// </summary>
public static class TextRenderer
{
    private const float RingSpacing = 1.5f;

    /// <summary>
    /// Renders a span of characters at the specified screen or world position.
    /// Zero heap allocation.
    /// </summary>
    /// <param name="spriteBatch">The target sprite batch.</param>
    /// <param name="font">The bitmap font asset.</param>
    /// <param name="text">The character span to render.</param>
    /// <param name="position">Top-left placement coordinates.</param>
    /// <param name="color">Text tint color.</param>
    /// <param name="scale">Scale multiplier (default 1.0).</param>
    /// <param name="depth">Render depth buffer value.</param>
    /// <param name="footY">2.5D base feet Y coordinate for depth sorting.</param>
    /// <param name="layer">Rendering layer index.</param>
    public static void DrawString(
        this SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        Vector2 position,
        ColorRgba color,
        float scale = 1.0f,
        float depth = 0f,
        float footY = 0f,
        int layer = 0)
    {
        ArgumentNullException.ThrowIfNull(font, nameof(font));

        TextLayoutEngine.LayoutAndDraw(
            spriteBatch,
            font.Atlas,
            font.Metrics,
            text,
            TextLayoutOptions.Default,
            position,
            color,
            scale,
            depth,
            footY,
            layer);
    }

    /// <summary>
    /// Renders text with customized layout constraints such as word wrapping and alignment.
    /// </summary>
    /// <param name="spriteBatch">The target sprite batch.</param>
    /// <param name="font">The bitmap font asset.</param>
    /// <param name="text">The character span to render.</param>
    /// <param name="position">Top-left placement coordinates.</param>
    /// <param name="options">Layout constraints and alignment.</param>
    /// <param name="color">Text tint color.</param>
    /// <param name="scale">Scale multiplier.</param>
    /// <param name="depth">Render depth buffer value.</param>
    /// <param name="footY">2.5D base feet Y coordinate for depth sorting.</param>
    /// <param name="layer">Rendering layer index.</param>
    public static void DrawString(
        this SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        Vector2 position,
        in TextLayoutOptions options,
        ColorRgba color,
        float scale = 1.0f,
        float depth = 0f,
        float footY = 0f,
        int layer = 0)
    {
        ArgumentNullException.ThrowIfNull(font, nameof(font));

        TextLayoutEngine.LayoutAndDraw(
            spriteBatch,
            font.Atlas,
            font.Metrics,
            text,
            options,
            position,
            color,
            scale,
            depth,
            footY,
            layer);
    }

    /// <summary>
    /// Renders text with a solid high-contrast outline around each glyph.
    /// Essential for MMORPG combat damage numbers and player nameplates so text remains readable against any terrain.
    /// </summary>
    /// <param name="spriteBatch">The target sprite batch.</param>
    /// <param name="font">The bitmap font asset.</param>
    /// <param name="text">The character span to render.</param>
    /// <param name="position">Top-left placement coordinates.</param>
    /// <param name="textColor">Primary fill color.</param>
    /// <param name="outlineColor">Solid outline border color.</param>
    /// <param name="thickness">Outline pixel thickness (default 1).</param>
    /// <param name="scale">Scale multiplier.</param>
    /// <param name="depth">Render depth buffer value.</param>
    /// <param name="footY">2.5D base feet Y coordinate for depth sorting.</param>
    /// <param name="layer">Rendering layer index.</param>
    public static void DrawOutlinedString(
        this SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        Vector2 position,
        ColorRgba textColor,
        ColorRgba outlineColor,
        int thickness = 1,
        float scale = 1.0f,
        float depth = 0f,
        float footY = 0f,
        int layer = 0)
    {
        ArgumentNullException.ThrowIfNull(font, nameof(font));

        StampOutline(spriteBatch, font, text, position, TextLayoutOptions.Default, outlineColor, OutlineOffset(font, thickness, scale), scale, depth, footY, layer);

        // Render foreground text on top
        TextLayoutEngine.LayoutAndDraw(
            spriteBatch,
            font.Atlas,
            font.Metrics,
            text,
            TextLayoutOptions.Default,
            position,
            textColor,
            scale,
            depth,
            footY,
            layer);
    }

    /// <summary>
    /// Renders text with customized layout options and a solid outline around each glyph.
    /// </summary>
    /// <param name="spriteBatch">The target sprite batch.</param>
    /// <param name="font">The bitmap font asset.</param>
    /// <param name="text">The character span to render.</param>
    /// <param name="position">Top-left placement coordinates.</param>
    /// <param name="options">Layout constraints and alignment.</param>
    /// <param name="textColor">Primary fill color.</param>
    /// <param name="outlineColor">Solid outline border color.</param>
    /// <param name="thickness">Outline pixel thickness (default 1).</param>
    /// <param name="scale">Scale multiplier.</param>
    /// <param name="depth">Render depth buffer value.</param>
    /// <param name="footY">2.5D base feet Y coordinate for depth sorting.</param>
    /// <param name="layer">Rendering layer index.</param>
    public static void DrawOutlinedString(
        this SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        Vector2 position,
        in TextLayoutOptions options,
        ColorRgba textColor,
        ColorRgba outlineColor,
        int thickness = 1,
        float scale = 1.0f,
        float depth = 0f,
        float footY = 0f,
        int layer = 0)
    {
        ArgumentNullException.ThrowIfNull(font, nameof(font));

        StampOutline(spriteBatch, font, text, position, in options, outlineColor, OutlineOffset(font, thickness, scale), scale, depth, footY, layer);

        TextLayoutEngine.LayoutAndDraw(
            spriteBatch,
            font.Atlas,
            font.Metrics,
            text,
            options,
            position,
            textColor,
            scale,
            depth,
            footY,
            layer);
    }

    /// <summary>
    /// Draws the copies that make the outline: a square ring at <paramref name="offset"/> and, for a wide outline, more
    /// rings inside it, with copies no further than <see cref="RingSpacing"/> apart, so the outline is solid at any width.
    /// </summary>
    private static void StampOutline(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        Vector2 position,
        in TextLayoutOptions options,
        ColorRgba outlineColor,
        float offset,
        float scale,
        float depth,
        float footY,
        int layer)
    {
        for (float radius = offset; radius > 0f; radius -= RingSpacing)
        {
            // Copies along each half side; one gives the eight directions of a thin outline.
            int steps = Math.Max(1, (int)MathF.Ceiling(radius / RingSpacing));
            for (int y = -steps; y <= steps; y++)
            {
                for (int x = -steps; x <= steps; x += y == -steps || y == steps ? 1 : steps * 2)
                {
                    TextLayoutEngine.LayoutAndDraw(
                        spriteBatch,
                        font.Atlas,
                        font.Metrics,
                        text,
                        options,
                        position + (new Vector2(x, y) * (radius / steps)),
                        outlineColor,
                        scale,
                        depth,
                        footY,
                        layer);
                }
            }
        }
    }

    /// <summary>
    /// The outline offset in layout units: <paramref name="thickness"/> texels at <paramref name="scale"/>, rounded to
    /// whole screen pixels for a font re-baked for a UI scale so every side of the outline is equally thick.
    /// </summary>
    private static float OutlineOffset(BitmapFont font, int thickness, float scale)
    {
        float offset = Math.Max(1, thickness) * scale;
        float texelsPerUnit = font.TexelsPerUnit;
        return texelsPerUnit == 1f
            ? MathF.Max(1f, MathF.Round(offset))
            : MathF.Max(1f, MathF.Round(offset * texelsPerUnit)) / texelsPerUnit;
    }
}
