// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.Graphics.Fonts.Atlases;

/// <summary>
/// Turns glyph bitmaps into a font: the one way into an atlas (ADR-146). Each glyph gets two cells, its face and its edge,
/// in one texture that keeps coverage only.
/// </summary>
public static class BitmapFontBaker
{
    /// <summary>
    /// Bakes <paramref name="glyphs"/> into a font that lays text out in layout units, <paramref name="texelsPerUnit"/> texels
    /// to the unit.
    /// </summary>
    /// <param name="device">Active graphics device.</param>
    /// <param name="name">Friendly font identifier.</param>
    /// <param name="metrics">The metrics of the font, in texels.</param>
    /// <param name="glyphs">The glyphs, their sizes and offsets in texels.</param>
    /// <param name="texelsPerUnit">Atlas texels per layout unit.</param>
    /// <param name="filter">How the atlas is sampled.</param>
    /// <param name="fallbackCodePoint">The glyph shown for a character the font lacks, or 0 for none.</param>
    /// <returns>GPU-backed <see cref="BitmapFont"/>.</returns>
    public static BitmapFont Bake(
        IGraphicsDevice device,
        string name,
        in FontMetrics metrics,
        ReadOnlySpan<GlyphBitmap> glyphs,
        float texelsPerUnit,
        TextureFilter filter,
        int fallbackCodePoint = 0)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(texelsPerUnit);

        float edgeWidth = GlyphEdge.WidthFor(texelsPerUnit);
        int margin = GlyphEdge.Margin(edgeWidth);

        // All faces first, then all edges: cells of a like height share their shelves.
        int count = glyphs.Length;
        (int Width, int Height)[] cells = new (int, int)[count * 2];
        for (int i = 0; i < count; i++)
        {
            GlyphBitmap glyph = glyphs[i];
            if (glyph.Width > 0 && glyph.Height > 0)
            {
                cells[i] = (glyph.Width, glyph.Height);
                cells[count + i] = (GlyphEdge.CellSize(glyph.Width, margin), GlyphEdge.CellSize(glyph.Height, margin));
            }
        }

        (int X, int Y)[] places = new (int, int)[cells.Length];
        (int atlasWidth, int atlasHeight) = GlyphAtlasPacker.Pack(cells, places);

        int byteCount = atlasWidth * atlasHeight;
        byte[] pixels = ArrayPool<byte>.Shared.Rent(byteCount);
        Texture2D? texture = null;
        try
        {
            pixels.AsSpan(0, byteCount).Clear();
            for (int i = 0; i < count; i++)
            {
                GlyphBitmap glyph = glyphs[i];
                if (cells[i].Width > 0)
                {
                    Copy(glyph.Coverage.Span, cells[i], places[i], pixels, atlasWidth);
                    byte[] edge = GlyphEdge.Bake(glyph.Coverage.Span, glyph.Width, glyph.Height, edgeWidth);
                    Copy(edge, cells[count + i], places[count + i], pixels, atlasWidth);
                }
            }

            texture = new Texture2D(
                device.Gl,
                device.StateCache,
                (uint)atlasWidth,
                (uint)atlasHeight,
                TextureFormat.Coverage8,
                filter,
                TextureWrap.ClampToEdge);
            texture.SetData(pixels.AsSpan(0, byteCount));

            float unit = 1f / texelsPerUnit;
            BitmapFontAtlas atlas = new(texture, texelsPerUnit);
            for (int i = 0; i < count; i++)
            {
                GlyphBitmap bitmap = glyphs[i];
                RectangleF face = Cell(cells[i], places[i]);
                RectangleF edge = Cell(cells[count + i], places[count + i]);
                FontGlyph glyph = new(bitmap.CodePoint, in face, bitmap.XOffset * unit, bitmap.YOffset * unit, bitmap.XAdvance * unit, edge: edge);
                atlas.AddGlyph(glyph);
                if (bitmap.CodePoint == fallbackCodePoint)
                {
                    atlas.FallbackGlyph = glyph;
                }
            }

            FontMetrics laidOut = new(metrics.FontSize * unit, metrics.LineHeight * unit, metrics.BaseLine * unit, metrics.SpaceWidth * unit, metrics.TabWidth * unit);
            BitmapFont font = new(name, atlas, in laidOut);
            texture = null;
            return font;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(pixels);
            texture?.Dispose();
        }
    }

    private static RectangleF Cell((int Width, int Height) size, (int X, int Y) place) =>
        new(place.X, place.Y, size.Width, size.Height);

    private static void Copy(ReadOnlySpan<byte> bitmap, (int Width, int Height) size, (int X, int Y) place, byte[] atlas, int atlasWidth)
    {
        for (int y = 0; y < size.Height; y++)
        {
            bitmap.Slice(y * size.Width, size.Width).CopyTo(atlas.AsSpan(((place.Y + y) * atlasWidth) + place.X, size.Width));
        }
    }
}
