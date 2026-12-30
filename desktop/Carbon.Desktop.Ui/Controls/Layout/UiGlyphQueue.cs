// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Ui.Controls.Layout;

/// <summary>
/// Pixel signs met while a text pass is written, drawn together after it. A sign comes from the skin's texture and words
/// from the font's: one in the middle of the other splits the batch into two more draws.
/// </summary>
internal sealed class UiGlyphQueue
{
    private const int Capacity = 32;

    private readonly (UiPixelGlyph Glyph, Vector2 Center, ColorRgba Color)[] _signs = new (UiPixelGlyph, Vector2, ColorRgba)[Capacity];
    private int _count;

    /// <summary>Keeps a sign centred on <paramref name="center"/> for <see cref="Draw"/>.</summary>
    public void Add(UiPixelGlyph glyph, Vector2 center, ColorRgba color) => _signs[_count++] = (glyph, center, color);

    /// <summary>Draws the signs kept, and forgets them.</summary>
    public void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        for (int i = 0; i < _count; i++)
        {
            UiPixelGlyphs.Draw(spriteBatch, skin, _signs[i].Glyph, _signs[i].Center, _signs[i].Color);
        }

        _count = 0;
    }
}
