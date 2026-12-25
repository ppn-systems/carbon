// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Graphics.Ui.NineSlice;

/// <summary>
/// Provides extension methods for rendering nine-slice panels and windows via <see cref="SpriteBatch"/>.
/// Zero heap allocation on draw hot paths.
/// </summary>
public static class NineSliceRenderer
{
    /// <summary>
    /// Renders a nine-slice panel whose corners and border strips are drawn <paramref name="cornerScale"/> destination units
    /// per source texel (a UI drawn at a fractional scale keeps its corners at a whole number of screen pixels per texel).
    /// </summary>
    /// <param name="spriteBatch">The target sprite batch.</param>
    /// <param name="texture">The panel skin texture.</param>
    /// <param name="sourceBounds">The pixel rectangle on the source texture.</param>
    /// <param name="margins">The border margins, in source texels.</param>
    /// <param name="destination">The destination rectangle on screen.</param>
    /// <param name="color">The color tint applied to the panel.</param>
    /// <param name="cornerScale">Destination units per source texel for the corners and border strips.</param>
    /// <param name="footY">2.5D base feet Y coordinate for Y-sorting.</param>
    public static void DrawNineSliceAtScale(
        this SpriteBatch spriteBatch,
        ITexture texture,
        in RectangleF sourceBounds,
        in NineSliceMargins margins,
        in RectangleF destination,
        ColorRgba color,
        float cornerScale,
        float footY = 0f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch, nameof(spriteBatch));
        ArgumentNullException.ThrowIfNull(texture, nameof(texture));

        if (destination.Width <= 0f || destination.Height <= 0f)
        {
            return;
        }

        NineSliceGrid grid = NineSliceGrid.Create(sourceBounds, margins, destination, cornerScale);
        float finalFootY = footY == 0f ? destination.Bottom : footY;

        // Render each valid slice
        DrawSlice(spriteBatch, texture, grid.SourceTopLeft, grid.DestTopLeft, color, finalFootY);
        DrawSlice(spriteBatch, texture, grid.SourceTopCenter, grid.DestTopCenter, color, finalFootY);
        DrawSlice(spriteBatch, texture, grid.SourceTopRight, grid.DestTopRight, color, finalFootY);

        DrawSlice(spriteBatch, texture, grid.SourceCenterLeft, grid.DestCenterLeft, color, finalFootY);
        DrawSlice(spriteBatch, texture, grid.SourceCenter, grid.DestCenter, color, finalFootY);
        DrawSlice(spriteBatch, texture, grid.SourceCenterRight, grid.DestCenterRight, color, finalFootY);

        DrawSlice(spriteBatch, texture, grid.SourceBottomLeft, grid.DestBottomLeft, color, finalFootY);
        DrawSlice(spriteBatch, texture, grid.SourceBottomCenter, grid.DestBottomCenter, color, finalFootY);
        DrawSlice(spriteBatch, texture, grid.SourceBottomRight, grid.DestBottomRight, color, finalFootY);
    }

    private static void DrawSlice(
        SpriteBatch spriteBatch,
        ITexture texture,
        in RectangleF source,
        in RectangleF dest,
        ColorRgba color,
        float footY)
    {
        if (dest.Width <= 0f || dest.Height <= 0f || source.Width <= 0f || source.Height <= 0f)
        {
            return;
        }

        Vector2 scale = new(dest.Width / source.Width, dest.Height / source.Height);
        Vector2 position = new(dest.X, dest.Y);

        spriteBatch.Draw(
            texture,
            position,
            source,
            color,
            rotation: 0f,
            origin: Vector2.Zero,
            scale: scale,
            footY: footY);
    }
}
