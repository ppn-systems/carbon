// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Hud.Inventory;

/// <summary>
/// Soft radial glow in the item's accent colour behind the icon of a tier 2+ item, so better gear stands out in a slot.
/// Drawn before the enhancement fill and the icon.
/// </summary>
public static class ItemTierBackdrop
{
    /// <summary>Lowest item tier that gets the backdrop.</summary>
    public const byte MinTier = 2;

    /// <summary>Alpha of the accent colour at the centre of the glow.</summary>
    public const byte InnerAlpha = 70;

    /// <summary>Glow radius as a share of the slot size.</summary>
    public const float RadiusShare = 0.48f;

    /// <summary>Gets the glow colours for an item of <paramref name="tier"/>, or <see langword="false"/> below <see cref="MinTier"/>.</summary>
    /// <param name="tier">Item tier.</param>
    /// <param name="accent">Item accent colour.</param>
    /// <param name="inner">Accent at <see cref="InnerAlpha"/>, for the centre.</param>
    /// <param name="outer">Accent at alpha 0, for the rim.</param>
    /// <returns>Whether the item gets a backdrop.</returns>
    public static bool TryGetColors(byte tier, ColorRgba accent, out ColorRgba inner, out ColorRgba outer)
    {
        if (tier < MinTier)
        {
            inner = default;
            outer = default;
            return false;
        }

        inner = new ColorRgba(accent.R, accent.G, accent.B, InnerAlpha);
        outer = new ColorRgba(accent.R, accent.G, accent.B, 0);
        return true;
    }

    /// <summary>Draws the backdrop for <paramref name="item"/> behind its icon, or nothing below <see cref="MinTier"/>.</summary>
    /// <param name="batch">Geometry batch.</param>
    /// <param name="item">Compiled item art (tier and accent colour).</param>
    /// <param name="center">Icon centre in screen pixels.</param>
    /// <param name="slotSize">Slot edge length in screen pixels.</param>
    public static void Draw(GeometryBatch batch, CompiledItemVectorArt item, Vector2 center, float slotSize)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(item);
        if (TryGetColors(item.Tier, item.AccentColor, out ColorRgba inner, out ColorRgba outer))
        {
            batch.FillRadialGradient(center, slotSize * RadiusShare, inner, outer);
        }
    }
}
