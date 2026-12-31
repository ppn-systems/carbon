// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering.Rigs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Items;

/// <summary>
/// The rim of a highly forged item (prompt 145): one art pixel in the band's colour outside the dark outline, made of
/// four offset silhouettes drawn before the item. It never replaces the outline. An item with an enchant aura carries
/// the aura there instead. Nothing allocates.
/// </summary>
internal static class ForgeRim
{
    // Share of the row's opacity the breathing rim keeps at its dimmest.
    private const float BreathFloor = 0.6f;

    /// <summary>Gets the rim opacity of <paramref name="style"/> at <paramref name="time"/> seconds.</summary>
    /// <param name="style">Band style.</param>
    /// <param name="time">Animation clock in seconds.</param>
    /// <returns>Alpha, <c>0</c> without a rim.</returns>
    public static byte AlphaAt(in EnhancementTierStyle style, float time)
    {
        if (style.RimBreathSeconds <= 0f)
        {
            return style.RimAlpha;
        }

        float wave = 0.5f + (0.5f * MathF.Cos(time / style.RimBreathSeconds * MathF.Tau));
        return (byte)(style.RimAlpha * (BreathFloor + ((1f - BreathFloor) * wave)));
    }

    /// <summary>Draws the rim of <paramref name="item"/>. Call before the item itself.</summary>
    /// <param name="batch">Geometry batch.</param>
    /// <param name="item">Item art.</param>
    /// <param name="center">Item centre.</param>
    /// <param name="scale">Design units to pixels (or world units).</param>
    /// <param name="rotationRad">Item rotation.</param>
    /// <param name="style">Band style.</param>
    /// <param name="px">One pixel in the batch's units.</param>
    /// <param name="time">Animation clock in seconds.</param>
    /// <param name="alpha">Overall opacity.</param>
    public static void Draw(
        GeometryBatch batch,
        CompiledItemVectorArt item,
        Vector2 center,
        float scale,
        float rotationRad,
        in EnhancementTierStyle style,
        float px,
        float time,
        byte alpha = 255)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(item);
        byte rimAlpha = AlphaAt(in style, time);
        if (rimAlpha == 0)
        {
            return;
        }

        ItemArtTint rim = ItemArtTint.Silhouette(new ColorRgba(style.Accent.R, style.Accent.G, style.Accent.B, rimAlpha));
        ItemShapePainter.Draw(batch, item, center + new Vector2(px, 0f), scale, rotationRad, in rim, alpha: alpha);
        ItemShapePainter.Draw(batch, item, center - new Vector2(px, 0f), scale, rotationRad, in rim, alpha: alpha);
        ItemShapePainter.Draw(batch, item, center + new Vector2(0f, px), scale, rotationRad, in rim, alpha: alpha);
        ItemShapePainter.Draw(batch, item, center - new Vector2(0f, px), scale, rotationRad, in rim, alpha: alpha);
    }
}
