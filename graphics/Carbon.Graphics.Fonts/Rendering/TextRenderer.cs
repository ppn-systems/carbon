// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;

namespace Carbon.Graphics.Fonts.Rendering;

/// <summary>
/// Provides extension methods on <see cref="SpriteBatch"/> for high-throughput, zero-allocation text rendering.
/// An outlined text is its baked edges with its faces over them: two quads a letter (ADR-146).
/// </summary>
public static class TextRenderer
{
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
    /// <param name="footY">2.5D base feet Y coordinate for Y-sorting.</param>
    public static void DrawString(
        this SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        Vector2 position,
        ColorRgba color,
        float scale = 1.0f,
        float footY = 0f)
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
            footY);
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
    /// <param name="footY">2.5D base feet Y coordinate for Y-sorting.</param>
    public static void DrawString(
        this SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        Vector2 position,
        in TextLayoutOptions options,
        ColorRgba color,
        float scale = 1.0f,
        float footY = 0f)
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
            footY);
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
    /// <param name="footY">2.5D base feet Y coordinate for Y-sorting.</param>
    public static void DrawOutlinedString(
        this SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        Vector2 position,
        ColorRgba textColor,
        ColorRgba outlineColor,
        int thickness = 1,
        float scale = 1.0f,
        float footY = 0f)
    {
        ArgumentNullException.ThrowIfNull(font, nameof(font));

        _ = thickness;
        DrawEdgeThenFace(spriteBatch, font, text, position, TextLayoutOptions.Default, textColor, outlineColor, scale, footY);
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
    /// <param name="footY">2.5D base feet Y coordinate for Y-sorting.</param>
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
        float footY = 0f)
    {
        ArgumentNullException.ThrowIfNull(font, nameof(font));

        _ = thickness;
        DrawEdgeThenFace(spriteBatch, font, text, position, in options, textColor, outlineColor, scale, footY);
    }

    // The edges of the whole text first, so that no edge lies on a neighbour's face.
    private static void DrawEdgeThenFace(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        Vector2 position,
        in TextLayoutOptions options,
        ColorRgba textColor,
        ColorRgba outlineColor,
        float scale,
        float footY)
    {
        TextLayoutEngine.LayoutAndDraw(spriteBatch, font.Atlas, font.Metrics, text, options, position, outlineColor, scale, footY, GlyphLayer.Edge);
        TextLayoutEngine.LayoutAndDraw(spriteBatch, font.Atlas, font.Metrics, text, options, position, textColor, scale, footY);
    }
}
