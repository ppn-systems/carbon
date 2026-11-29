// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Graphics.Fonts.Model;

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>
/// CPU-rasterized RGBA8 font atlas and layout metrics decoded from a TrueType (<c>.ttf</c>) font file.
/// </summary>
public sealed class TrueTypeRasterizedFont
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TrueTypeRasterizedFont"/> class.
    /// </summary>
    /// <param name="name">Friendly font name.</param>
    /// <param name="atlasWidth">Packed atlas width in pixels.</param>
    /// <param name="atlasHeight">Packed atlas height in pixels.</param>
    /// <param name="rgbaPixels">Packed RGBA8 bitmap buffer.</param>
    /// <param name="metrics">Font-wide layout metrics.</param>
    /// <param name="glyphs">Rasterized printable glyph entries.</param>
    public TrueTypeRasterizedFont(
        string name,
        uint atlasWidth,
        uint atlasHeight,
        byte[] rgbaPixels,
        in FontMetrics metrics,
        IReadOnlyList<RasterizedGlyphInfo> glyphs)
    {
        ArgumentException.ThrowIfNullOrEmpty(name, nameof(name));
        ArgumentNullException.ThrowIfNull(rgbaPixels);
        ArgumentNullException.ThrowIfNull(glyphs);

        this.Name = name;
        this.AtlasWidth = atlasWidth;
        this.AtlasHeight = atlasHeight;
        this.RgbaPixels = rgbaPixels;
        this.Metrics = metrics;
        this.Glyphs = glyphs;
    }

    /// <summary>Gets the font name.</summary>
    public string Name { get; }

    /// <summary>Gets the atlas texture width in pixels.</summary>
    public uint AtlasWidth { get; }

    /// <summary>Gets the atlas texture height in pixels.</summary>
    public uint AtlasHeight { get; }

    /// <summary>Gets the RGBA8 bitmap buffer.</summary>
    public byte[] RgbaPixels { get; }

    /// <summary>Gets the decoded font metrics.</summary>
    public FontMetrics Metrics { get; }

    /// <summary>Gets the packed glyph entries.</summary>
    public IReadOnlyList<RasterizedGlyphInfo> Glyphs { get; }
}
