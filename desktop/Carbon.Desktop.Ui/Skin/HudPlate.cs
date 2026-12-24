// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>
/// The one plate of the HUD (docs/art/look.md rule 9): night glass with a hairline, a top light and a drop shadow. Meaning
/// is a bar, never a coloured outline. It draws flat fills from the skin atlas, so it adds no draw call.
/// </summary>
public static class HudPlate
{
    /// <summary>How far the drop shadow reaches below the plate.</summary>
    public const float ShadowOffset = 2f;

    /// <summary>Height of the optional top line.</summary>
    public const float AccentHeight = 2f;

    /// <summary>Width of the optional left bar.</summary>
    public const float EdgeWidth = 3f;

    private static readonly ColorRgba s_shadow = new(4, 6, 12, 110);
    private static readonly ColorRgba s_fill = new(11, 15, 24, 214);
    private static readonly ColorRgba s_topLight = new(255, 255, 255, 18);

    /// <summary>Draws the plate in a skin pass.</summary>
    /// <param name="spriteBatch">The begun sprite batch.</param>
    /// <param name="skin">The skin whose atlas the fills come from.</param>
    /// <param name="bounds">The plate; the shadow reaches <see cref="ShadowOffset"/> below it.</param>
    /// <param name="accent">Colour of the line along the top, for example <see cref="UiPalette.Ember"/>; none when its alpha is 0.</param>
    /// <param name="edge">Colour of the bar down the left side that carries a meaning; none when its alpha is 0.</param>
    /// <param name="opacity">Fades the whole plate while it enters or leaves.</param>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, ColorRgba accent = default, ColorRgba edge = default, float opacity = 1f)
    {
        ArgumentNullException.ThrowIfNull(skin);

        // Only the part that shows: under the glass a full shadow would darken the plate itself.
        skin.DrawFill(spriteBatch, new RectangleF(bounds.X, bounds.Bottom, bounds.Width, ShadowOffset), s_shadow.WithAlphaFactor(opacity));
        skin.DrawFill(spriteBatch, in bounds, s_fill.WithAlphaFactor(opacity));
        skin.DrawOutline(spriteBatch, in bounds, UiPalette.Hairline.WithAlphaFactor(opacity));
        skin.DrawFill(spriteBatch, new RectangleF(bounds.X + 1f, bounds.Y + 1f, bounds.Width - 2f, 1f), s_topLight.WithAlphaFactor(opacity));
        if (accent.A > 0)
        {
            skin.DrawFill(spriteBatch, new RectangleF(bounds.X, bounds.Y, bounds.Width, AccentHeight), accent.WithAlphaFactor(opacity));
        }

        if (edge.A > 0)
        {
            skin.DrawFill(spriteBatch, new RectangleF(bounds.X, bounds.Y, EdgeWidth, bounds.Height), edge.WithAlphaFactor(opacity));
        }
    }
}
