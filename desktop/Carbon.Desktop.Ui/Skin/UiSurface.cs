// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>Cards of in-world windows (docs/art/hud-ui.md).</summary>
public static class UiSurface
{
    /// <summary>Draws a card: a faint fill with a lit top edge and no outline.</summary>
    public static void DrawCard(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.DrawFill(spriteBatch, in bounds, UiPalette.GlassCard);
        skin.DrawEdge(spriteBatch, in bounds, UiSide.Top, 1f, UiPalette.CardLight);
    }
}
