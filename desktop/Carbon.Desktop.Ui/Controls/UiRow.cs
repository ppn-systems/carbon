// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Ui.Controls;

/// <summary>The one list row: faint at rest, lighter when hovered, with an ember bar on the left when chosen.</summary>
internal static class UiRow
{
    public const float ChosenBarWidth = 3f;

    private static readonly ColorRgba s_rest = new(255, 255, 255, 10);
    private static readonly ColorRgba s_hover = new(255, 255, 255, 24);
    private static readonly ColorRgba s_chosen = new(255, 255, 255, 32);

    /// <summary>Draws the row in a skin pass.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, bool hover, bool chosen = false)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.DrawFill(spriteBatch, in bounds, chosen ? s_chosen : hover ? s_hover : s_rest);
        if (chosen)
        {
            skin.DrawEdge(spriteBatch, in bounds, UiSide.Left, ChosenBarWidth, UiPalette.Ember);
        }
    }
}
