// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Model;

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>
/// Packs rasterized glyph bitmaps into a power-of-two RGBA8 texture atlas with 2-pixel cell padding.
/// </summary>
internal static class TrueTypeAtlasPacker
{
    private const int CellPadding = 2;
    private const int NarrowAtlasWidth = 256;
    private const int WideAtlasWidth = 512;
    private const int WideAtlasGlyphThreshold = 256;

    public static TrueTypeRasterizedFont Pack(
        string name,
        IReadOnlyList<TrueTypeGlyphBitmap> glyphs,
        in FontMetrics metrics)
    {
        int atlasWidth = glyphs.Count > WideAtlasGlyphThreshold ? WideAtlasWidth : NarrowAtlasWidth;

        // Pack into power-of-two atlas height with 2px cell margins.
        int cursorX = CellPadding;
        int cursorY = CellPadding;
        int rowHeight = 0;
        for (int i = 0; i < glyphs.Count; i++)
        {
            TrueTypeGlyphBitmap g = glyphs[i];
            if (g.Width <= 0 || g.Height <= 0)
            {
                continue;
            }

            if (cursorX + g.Width + CellPadding > atlasWidth)
            {
                cursorX = CellPadding;
                cursorY += rowHeight + CellPadding;
                rowHeight = 0;
            }

            cursorX += g.Width + CellPadding;
            if (g.Height > rowHeight)
            {
                rowHeight = g.Height;
            }
        }

        int requiredHeight = cursorY + rowHeight + CellPadding;
        int atlasHeight = 64;
        while (atlasHeight < requiredHeight)
        {
            atlasHeight *= 2;
        }

        byte[] atlasPixels = new byte[atlasWidth * atlasHeight * 4];
        // Pre-fill RGB with white (A=0) so Linear filtering under NonPremultiplied alpha never fringes toward black.
        for (int i = 0; i < atlasPixels.Length; i += 4)
        {
            atlasPixels[i] = 255;
            atlasPixels[i + 1] = 255;
            atlasPixels[i + 2] = 255;
        }

        List<RasterizedGlyphInfo> glyphInfos = new(glyphs.Count);

        cursorX = CellPadding;
        cursorY = CellPadding;
        rowHeight = 0;
        for (int i = 0; i < glyphs.Count; i++)
        {
            TrueTypeGlyphBitmap g = glyphs[i];
            if (g.Width <= 0 || g.Height <= 0)
            {
                glyphInfos.Add(new RasterizedGlyphInfo(g.CodePoint, new RectangleF(0f, 0f, 0f, 0f), 0f, 0f, g.XAdvance));
                continue;
            }

            if (cursorX + g.Width + CellPadding > atlasWidth)
            {
                cursorX = CellPadding;
                cursorY += rowHeight + CellPadding;
                rowHeight = 0;
            }

            for (int py = 0; py < g.Height; py++)
            {
                for (int px = 0; px < g.Width; px++)
                {
                    byte cov = g.Alpha[(py * g.Width) + px];
                    if (cov == 0)
                    {
                        continue;
                    }

                    int dstIdx = (((cursorY + py) * atlasWidth) + cursorX + px) * 4;
                    atlasPixels[dstIdx + 3] = cov;
                }
            }

            RectangleF bounds = new(cursorX, cursorY, g.Width, g.Height);
            glyphInfos.Add(new RasterizedGlyphInfo(g.CodePoint, bounds, g.XOffset, g.YOffset, g.XAdvance));

            cursorX += g.Width + CellPadding;
            if (g.Height > rowHeight)
            {
                rowHeight = g.Height;
            }
        }

        return new TrueTypeRasterizedFont(name, (uint)atlasWidth, (uint)atlasHeight, atlasPixels, in metrics, glyphInfos);
    }
}
