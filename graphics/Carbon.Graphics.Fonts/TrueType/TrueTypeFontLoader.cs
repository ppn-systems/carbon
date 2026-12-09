// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>
/// Zero-dependency, Native-AOT-safe TrueType (<c>.ttf</c>) rasterizer producing packed RGBA8 glyph atlases
/// compatible with <see cref="BitmapFont"/> without requiring external native font libraries.
/// Supports ordered multi-face font stacks so a fallback face can fill glyphs the primary face lacks (ADR-023 D5).
/// </summary>
public static class TrueTypeFontLoader
{
    /// <summary>
    /// Parses a TrueType font payload and rasterizes printable ASCII (<c>32..126</c>) glyphs at <paramref name="pixelSize"/>.
    /// </summary>
    /// <param name="name">Friendly font identifier.</param>
    /// <param name="ttfData">Raw bytes of the <c>.ttf</c> file.</param>
    /// <param name="pixelSize">Target pixel height.</param>
    /// <returns>CPU-side packed atlas pixels and glyph metrics.</returns>
    public static TrueTypeRasterizedFont RasterizeAscii(string name, ReadOnlySpan<byte> ttfData, float pixelSize = 16f)
    {
        ArgumentException.ThrowIfNullOrEmpty(name, nameof(name));
        return Rasterize(name, [new FontFaceSource(name, ttfData.ToArray(), pixelSize)], UnicodeGlyphRanges.Ascii);
    }

    /// <summary>
    /// Rasterizes every code point of <paramref name="ranges"/> found in the ordered <paramref name="faces"/> stack.
    /// The first face defines line metrics and the baseline; a later face only supplies code points that every earlier face lacks.
    /// Code points no face maps are skipped (they render as the atlas fallback glyph).
    /// </summary>
    /// <param name="name">Friendly font identifier.</param>
    /// <param name="faces">Ordered face stack; must contain at least one face.</param>
    /// <param name="ranges">Code-point ranges to bake.</param>
    /// <returns>CPU-side packed atlas pixels and glyph metrics.</returns>
    public static TrueTypeRasterizedFont Rasterize(string name, IReadOnlyList<FontFaceSource> faces, IReadOnlyList<CodePointRange> ranges)
    {
        ArgumentException.ThrowIfNullOrEmpty(name, nameof(name));
        List<TrueTypeGlyphBitmap> renderedGlyphs = RasterizeGlyphs(faces, ranges, out FontMetrics metrics);
        return TrueTypeAtlasPacker.Pack(name, renderedGlyphs, in metrics);
    }

    private static List<TrueTypeGlyphBitmap> RasterizeGlyphs(
        IReadOnlyList<FontFaceSource> faces,
        IReadOnlyList<CodePointRange> ranges,
        out FontMetrics metrics)
    {
        ArgumentNullException.ThrowIfNull(faces);
        ArgumentNullException.ThrowIfNull(ranges);
        if (faces.Count == 0)
        {
            throw new ArgumentException("At least one font face is required.", nameof(faces));
        }

        TrueTypeTableReader[] layouts = new TrueTypeTableReader[faces.Count];
        for (int i = 0; i < faces.Count; i++)
        {
            layouts[i] = TrueTypeTableReader.Parse(faces[i]);
        }

        TrueTypeTableReader primary = layouts[0];
        float pixelSize = faces[0].PixelSize;
        float primaryScale = pixelSize / primary.UnitsPerEm;
        float baselinePx = MathF.Round(primary.Ascent * primaryScale);
        float lineHeightPx = MathF.Ceiling((primary.Ascent - primary.Descent + primary.LineGap) * primaryScale);
        if (lineHeightPx < pixelSize)
        {
            lineHeightPx = pixelSize;
        }

        int spaceGlyphId = primary.MapCodePoint(' ');
        float spaceAdvance = primary.ReadAdvanceWidth(spaceGlyphId) * primaryScale;
        if (spaceAdvance <= 0.5f)
        {
            spaceAdvance = MathF.Round(pixelSize * 0.35f);
        }

        List<TrueTypeGlyphBitmap> renderedGlyphs = new(128);
        TrueTypeGlyphRasterizer rasterizer = new();
        HashSet<int> seen = [];

        for (int r = 0; r < ranges.Count; r++)
        {
            CodePointRange range = ranges[r];
            for (int cp = range.First; cp <= range.Last; cp++)
            {
                if (!seen.Add(cp))
                {
                    continue;
                }

                int faceIndex = -1;
                int glyphId = 0;
                for (int f = 0; f < layouts.Length; f++)
                {
                    glyphId = layouts[f].MapCodePoint(cp);
                    if (glyphId != 0 || (cp == ' ' && f == 0))
                    {
                        faceIndex = f;
                        break;
                    }
                }

                if (faceIndex < 0)
                {
                    continue;
                }

                TrueTypeGlyphBitmap bitmap = rasterizer.RasterizeGlyph(
                    layouts[faceIndex],
                    cp,
                    glyphId,
                    faces[faceIndex].PixelSize,
                    baselinePx,
                    spaceAdvance);
                renderedGlyphs.Add(bitmap);
            }
        }

        metrics = new FontMetrics(pixelSize, lineHeightPx, baselinePx, spaceAdvance, spaceAdvance * 4f);
        return renderedGlyphs;
    }

    /// <summary>
    /// Returns whether the TrueType font in <paramref name="ttfData"/> maps <paramref name="codePoint"/> to a real glyph
    /// (used by font-coverage CI guards).
    /// </summary>
    /// <param name="ttfData">Raw bytes of the <c>.ttf</c> file.</param>
    /// <param name="codePoint">Unicode code point.</param>
    /// <returns><see langword="true"/> when the cmap maps the code point to a glyph other than <c>.notdef</c>.</returns>
    public static bool HasGlyph(ReadOnlySpan<byte> ttfData, int codePoint) =>
        TrueTypeTableReader.HasGlyph(ttfData, codePoint);

    /// <summary>
    /// Rasterizes a TrueType font payload (printable ASCII) and uploads the packed atlas onto <paramref name="device"/>.
    /// </summary>
    /// <param name="name">Friendly font identifier.</param>
    /// <param name="device">Active graphics device.</param>
    /// <param name="ttfData">Raw bytes of the <c>.ttf</c> file.</param>
    /// <param name="pixelSize">Target pixel height.</param>
    /// <returns>GPU-backed <see cref="BitmapFont"/>.</returns>
    public static BitmapFont CreateFromTrueType(string name, IGraphicsDevice device, ReadOnlySpan<byte> ttfData, float pixelSize = 16f) =>
        CreateFromTrueType(name, device, [new FontFaceSource(name, ttfData.ToArray(), pixelSize)], UnicodeGlyphRanges.Ascii, texelsPerUnit: 1f);

    /// <summary>
    /// Rasterizes an ordered face stack over <paramref name="ranges"/> and uploads the packed atlas onto <paramref name="device"/>.
    /// </summary>
    /// <param name="name">Friendly font identifier.</param>
    /// <param name="device">Active graphics device.</param>
    /// <param name="faces">Ordered face stack (primary first).</param>
    /// <param name="ranges">Code-point ranges to bake.</param>
    /// <returns>GPU-backed <see cref="BitmapFont"/>.</returns>
    public static BitmapFont CreateFromTrueType(string name, IGraphicsDevice device, IReadOnlyList<FontFaceSource> faces, IReadOnlyList<CodePointRange> ranges) =>
        CreateFromTrueType(name, device, faces, ranges, texelsPerUnit: 1f);

    /// <summary>
    /// Rasterizes an ordered face stack <paramref name="texelsPerUnit"/> times larger than each face's pixel size and uploads
    /// it as a font that lays text out exactly like the unscaled one (<see cref="BitmapFontAtlas.TexelsPerUnit"/>): for a UI
    /// drawn <paramref name="texelsPerUnit"/> times larger, every glyph texel then covers one screen pixel.
    /// </summary>
    /// <param name="name">Friendly font identifier.</param>
    /// <param name="device">Active graphics device.</param>
    /// <param name="faces">Ordered face stack (primary first) at their unscaled pixel sizes.</param>
    /// <param name="ranges">Code-point ranges to bake.</param>
    /// <param name="texelsPerUnit">The UI scale the font is baked for (1 = the faces' own size).</param>
    /// <returns>GPU-backed <see cref="BitmapFont"/>.</returns>
    public static BitmapFont CreateFromTrueType(string name, IGraphicsDevice device, IReadOnlyList<FontFaceSource> faces, IReadOnlyList<CodePointRange> ranges, float texelsPerUnit)
    {
        ArgumentException.ThrowIfNullOrEmpty(name, nameof(name));
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(faces);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(texelsPerUnit, nameof(texelsPerUnit));

        IReadOnlyList<FontFaceSource> effectiveFaces = ScaleFaces(faces, texelsPerUnit);
        List<TrueTypeGlyphBitmap> renderedGlyphs = RasterizeGlyphs(effectiveFaces, ranges, out FontMetrics metrics);
        List<RasterizedGlyphInfo> glyphInfos = TrueTypeAtlasPacker.PackPooled(
            renderedGlyphs,
            out uint atlasWidth,
            out uint atlasHeight,
            out byte[] rentedBuffer,
            out int byteCount);

        Texture2D? texture = null;
        BitmapFont? font = null;
        try
        {
            texture = new Texture2D(
                device.Gl,
                device.StateCache,
                atlasWidth,
                atlasHeight,
                TextureFormat.Rgba8,
                TextureFilter.Linear,
                TextureWrap.ClampToEdge);
            texture.SetData(rentedBuffer.AsSpan(0, byteCount));
            font = CreateFontCore(name, in metrics, glyphInfos, texture, texelsPerUnit);
            texture = null;
            BitmapFont result = font;
            font = null;
            return result;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rentedBuffer);
            font?.Dispose();
            texture?.Dispose();
        }
    }

    /// <summary>
    /// Rasterizes an ordered face stack <paramref name="texelsPerUnit"/> times larger than each face's pixel size
    /// (CPU only; <see cref="CreateFont"/> turns the result into a font).
    /// </summary>
    /// <param name="name">Friendly font name.</param>
    /// <param name="faces">Ordered face stack (primary first) at their unscaled pixel sizes.</param>
    /// <param name="ranges">Code-point ranges to bake.</param>
    /// <param name="texelsPerUnit">The UI scale the font is baked for (1 = the faces' own size).</param>
    /// <returns>The packed atlas and metrics, in texels.</returns>
    public static TrueTypeRasterizedFont RasterizeAtScale(string name, IReadOnlyList<FontFaceSource> faces, IReadOnlyList<CodePointRange> ranges, float texelsPerUnit)
    {
        ArgumentNullException.ThrowIfNull(faces);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(texelsPerUnit, nameof(texelsPerUnit));
        return Rasterize(name, ScaleFaces(faces, texelsPerUnit), ranges);
    }

    private static IReadOnlyList<FontFaceSource> ScaleFaces(IReadOnlyList<FontFaceSource> faces, float texelsPerUnit)
    {
        if (texelsPerUnit == 1f)
        {
            return faces;
        }

        FontFaceSource[] scaled = new FontFaceSource[faces.Count];
        for (int i = 0; i < faces.Count; i++)
        {
            scaled[i] = new FontFaceSource(faces[i].Name, faces[i].Data, faces[i].PixelSize * texelsPerUnit);
        }

        return scaled;
    }

    /// <summary>
    /// Builds a <see cref="BitmapFont"/> over <paramref name="texture"/> (which holds <paramref name="rasterized"/>'s pixels)
    /// whose offsets, advances and metrics are divided by <paramref name="texelsPerUnit"/> into layout units.
    /// </summary>
    /// <param name="rasterized">The rasterized atlas and metrics, in texels.</param>
    /// <param name="texture">The texture holding the atlas pixels; the font owns it from here.</param>
    /// <param name="texelsPerUnit">The UI scale the atlas was baked for.</param>
    /// <returns>The font.</returns>
    public static BitmapFont CreateFont(TrueTypeRasterizedFont rasterized, ITexture texture, float texelsPerUnit = 1f)
    {
        ArgumentNullException.ThrowIfNull(rasterized);
        return CreateFontCore(rasterized.Name, rasterized.Metrics, rasterized.Glyphs, texture, texelsPerUnit);
    }

    private static BitmapFont CreateFontCore(
        string name,
        in FontMetrics metrics,
        IReadOnlyList<RasterizedGlyphInfo> glyphs,
        ITexture texture,
        float texelsPerUnit)
    {
        ArgumentNullException.ThrowIfNull(texture);
        float u = 1f / texelsPerUnit;
        BitmapFontAtlas atlas = new(texture, texelsPerUnit);
        for (int i = 0; i < glyphs.Count; i++)
        {
            RasterizedGlyphInfo g = glyphs[i];
            RectangleF rect = g.Bounds;
            FontGlyph glyph = new(g.CodePoint, in rect, g.XOffset * u, g.YOffset * u, g.XAdvance * u);
            atlas.AddGlyph(glyph);
            if (g.CodePoint == '?')
            {
                atlas.FallbackGlyph = glyph;
            }
        }

        FontMetrics m = new(metrics.FontSize * u, metrics.LineHeight * u, metrics.BaseLine * u, metrics.SpaceWidth * u, metrics.TabWidth * u);
        return new BitmapFont(name, atlas, in m);
    }
}
