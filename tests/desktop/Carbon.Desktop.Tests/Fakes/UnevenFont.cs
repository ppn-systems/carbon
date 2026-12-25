// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using NSubstitute;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>A font of uneven advances and a few kerning pairs, against which text is measured and cut.</summary>
internal static class UnevenFont
{
    public static BitmapFont Create()
    {
        BitmapFontAtlas atlas = new(Substitute.For<ITexture>());
        for (char c = ' '; c <= '~'; c++)
        {
            // Uneven advances so the cut point varies with the text.
            float advance = c is 'i' or 'l' or '.' or ',' ? 4f : (c is 'm' or 'w' or 'M' or 'W' ? 13f : 8f + (c % 3));
            atlas.AddGlyph(new FontGlyph(c, new RectangleF(0f, 0f, advance, 16f), 0f, 0f, advance));
        }

        // Kerning against the ellipsis, the case where measuring parts separately would differ.
        atlas.AddKerning('e', '.', -2f);
        atlas.AddKerning('V', '.', -3f);
        atlas.AddKerning('A', 'V', -2f);
        return new BitmapFont("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
    }
}
