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

    /// <summary>Draws the backdrop for <paramref name="item"/> centred in a slot, or nothing below <see cref="MinTier"/>.</summary>
    /// <param name="batch">Geometry batch.</param>
    /// <param name="item">Compiled item art (tier and accent colour).</param>
    /// <param name="center">Slot centre in screen pixels.</param>
    /// <param name="slotSize">Slot edge length in screen pixels.</param>
    public static void Draw(GeometryBatch batch, CompiledItemVectorArt item, Vector2 center, float slotSize)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(item);
        if (item.Tier < MinTier)
        {
            return;
        }

        ColorRgba accent = item.AccentColor;
        batch.FillRadialGradient(
            center,
            slotSize * RadiusShare,
            new ColorRgba(accent.R, accent.G, accent.B, InnerAlpha),
            new ColorRgba(accent.R, accent.G, accent.B, 0));
    }
}
