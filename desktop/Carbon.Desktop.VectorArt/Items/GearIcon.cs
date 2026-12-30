// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.VectorArt.Items;

/// <summary>
/// Draws an item icon with both of its gear effects (prompt #19): the enchant aura around it, the forge sheen on it, and
/// the near-side aura motes in front. Use it wherever an item that can be forged or enchanted is shown (slots, tooltips,
/// the forge and enchant windows). Nothing allocates.
/// </summary>
internal static class GearIcon
{
    /// <summary>Draws <paramref name="item"/> centred on <paramref name="center"/> at <paramref name="size"/> pixels.</summary>
    /// <param name="batch">Geometry batch (HUD pass).</param>
    /// <param name="item">Item art.</param>
    /// <param name="center">Icon centre in pixels.</param>
    /// <param name="size">Icon size in pixels (the art spans 20 design units).</param>
    /// <param name="upgradeLevel">Forge level.</param>
    /// <param name="glow">Enchant aura (line count and category).</param>
    /// <param name="time">HUD clock in seconds.</param>
    /// <param name="quality">Graphics quality.</param>
    /// <param name="alpha">Overall opacity.</param>
    public static void Draw(
        GeometryBatch batch,
        CompiledItemVectorArt item,
        Vector2 center,
        float size,
        byte upgradeLevel,
        EnchantGlow glow,
        float time,
        GraphicsQuality quality,
        byte alpha = 255)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(item);
        float scale = size / 20f;
        // On the art-pixel grid one stroke is one art pixel; the effects move on the same squares as the item.
        float px = batch.MinLineThickness > 0f ? batch.MinLineThickness : MathF.Max(1f, MathF.Round(size / 40f));
        Vector2 orbit = new(MathF.Round(size * 0.5f), MathF.Round(size * 0.4f));
        bool aura = alpha == 255 && glow.Lines > 0;
        if (aura)
        {
            EnchantAura.DrawBehind(batch, item, center, scale, 0f, glow, px, orbit, time, quality);
        }

        ForgeSheen.Draw(batch, item, center, scale, 0f, upgradeLevel, px, time, quality, alpha, aura);

        if (alpha == 255)
        {
            EnchantAura.DrawInFront(batch, center, glow, px, orbit, time, quality);
        }
    }
}
