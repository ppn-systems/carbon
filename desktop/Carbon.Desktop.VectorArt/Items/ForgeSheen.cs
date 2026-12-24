// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.VectorArt.Items;

/// <summary>
/// Forge enhancement drawn on the item itself (prompt #19): the item's metal takes the ramp of its level band
/// (<see cref="EnhancementTierStyles"/>) while the outline stays as authored, from +7 a rim (<see cref="ForgeRim"/>) and
/// a light sweep, and +10 adds three twinkling sparkle pixels along its blade or head. At Low quality only the ramp
/// shows. Draws the item in place of
/// <see cref="VectorRigRenderer.DrawItemIcon"/>; the same code draws held weapons. Nothing allocates.
/// </summary>
internal static class ForgeSheen
{
    // Share of each sweep period the light band spends crossing the item; the rest is a pause.
    private const float SweepShare = 0.5f;
    private const float SweepWidth = 7f;
    private const float MaxSweepStrength = 0.6f;

    private static readonly ColorRgba s_sparkleCore = new(255, 252, 228, 255);
    private static readonly ColorRgba s_sparkleArm = new(255, 222, 120, 255);
    private static readonly float[] s_sparkleAlong = [1f, 0.62f, 0.3f];

    /// <summary>
    /// Gets the quality gear effects are drawn at under <paramref name="settings"/>: with reduced flashes they stay
    /// still, as at Low.
    /// </summary>
    /// <param name="settings">Interface settings.</param>
    /// <returns>The quality.</returns>
    public static GraphicsQuality QualityFor(UiSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.ReduceFlashes ? GraphicsQuality.Low : settings.EffectiveGraphicsQuality;
    }

    /// <summary>Draws <paramref name="item"/> forged to <paramref name="level"/>.</summary>
    /// <param name="batch">Geometry batch.</param>
    /// <param name="item">Item art.</param>
    /// <param name="center">Item centre.</param>
    /// <param name="scale">Design units to pixels (or world units).</param>
    /// <param name="rotationRad">Item rotation.</param>
    /// <param name="level">Enhancement level (<c>0</c> draws the item as authored).</param>
    /// <param name="px">One pixel in the batch's units (sparkle block size).</param>
    /// <param name="time">Animation clock in seconds.</param>
    /// <param name="quality">Graphics quality (Low: the ramp only, no rim, sweep or sparkles).</param>
    /// <param name="alpha">Overall opacity.</param>
    public static void Draw(
        GeometryBatch batch,
        CompiledItemVectorArt item,
        Vector2 center,
        float scale,
        float rotationRad,
        byte level,
        float px,
        float time,
        GraphicsQuality quality,
        byte alpha = 255)
    {
        if (level > 0 && quality != GraphicsQuality.Low)
        {
            ForgeRim.Draw(batch, item, center, scale, rotationRad, in EnhancementTierStyles.Get(level), px, time, alpha);
        }

        DrawUnrimmed(batch, item, center, scale, rotationRad, level, px, time, quality, alpha);
    }

    /// <summary>
    /// <see cref="Draw"/> without the rim, for an item whose enchant aura already occupies the pixel outside its
    /// outline.
    /// </summary>
    /// <param name="batch">See <see cref="Draw"/>.</param>
    /// <param name="item">See <see cref="Draw"/>.</param>
    /// <param name="center">See <see cref="Draw"/>.</param>
    /// <param name="scale">See <see cref="Draw"/>.</param>
    /// <param name="rotationRad">See <see cref="Draw"/>.</param>
    /// <param name="level">See <see cref="Draw"/>.</param>
    /// <param name="px">See <see cref="Draw"/>.</param>
    /// <param name="time">See <see cref="Draw"/>.</param>
    /// <param name="quality">See <see cref="Draw"/>.</param>
    /// <param name="alpha">See <see cref="Draw"/>.</param>
    public static void DrawUnrimmed(
        GeometryBatch batch,
        CompiledItemVectorArt item,
        Vector2 center,
        float scale,
        float rotationRad,
        byte level,
        float px,
        float time,
        GraphicsQuality quality,
        byte alpha = 255)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(item);
        if (level == 0)
        {
            VectorRigRenderer.DrawItemShapes(batch, item, center, scale, rotationRad, ItemArtTint.None, alpha: alpha);
            return;
        }

        ref readonly EnhancementTierStyle style = ref EnhancementTierStyles.Get(level);
        ItemLightSweep sweep = quality == GraphicsQuality.Low ? default : GetSweep(in style, time);
        VectorRigRenderer.DrawItemShapes(batch, item, center, scale, rotationRad, style.Tint, in sweep, alpha);
        if (style.Sparkles > 0 && quality != GraphicsQuality.Low)
        {
            DrawSparkles(batch, item, center, scale, rotationRad, style.Sparkles, px, time);
        }
    }

    /// <summary>Gets the light band of <paramref name="style"/> at <paramref name="time"/> (inactive between sweeps).</summary>
    /// <param name="style">Band style.</param>
    /// <param name="time">Animation clock in seconds.</param>
    /// <returns>The sweep.</returns>
    public static ItemLightSweep GetSweep(in EnhancementTierStyle style, float time)
    {
        if (!style.HasSweep)
        {
            return default;
        }

        float wrapped = time % style.SweepPeriod;
        float phase = (wrapped < 0f ? wrapped + style.SweepPeriod : wrapped) / style.SweepPeriod;
        return phase > SweepShare ? default : new ItemLightSweep(phase / SweepShare, style.Sparkles > 0 ? MaxSweepStrength : 0.5f, SweepWidth);
    }

    private static void DrawSparkles(GeometryBatch batch, CompiledItemVectorArt item, Vector2 center, float scale, float rotationRad, int count, float px, float time)
    {
        float cos = MathF.Cos(rotationRad);
        float sin = MathF.Sin(rotationRad);
        Vector2 grip = item.GripPoint;
        Vector2 axis = item.TipPoint - grip;
        for (int i = 0; i < count && i < s_sparkleAlong.Length; i++)
        {
            float wave = MathF.Sin((time * 2.6f) + (i * 2.1f));
            if (wave < 0.15f)
            {
                continue;
            }

            Vector2 local = (grip + (axis * s_sparkleAlong[i])) * scale;
            Vector2 at = center + new Vector2((local.X * cos) - (local.Y * sin), (local.X * sin) + (local.Y * cos));
            int arm = wave > 0.75f ? 2 : 1;
            float cx = MathF.Floor(at.X / px) * px;
            float cy = MathF.Floor(at.Y / px) * px;
            for (int k = 1; k <= arm; k++)
            {
                float d = k * px;
                ColorRgba c = k == arm ? s_sparkleArm.WithAlphaFactor(0.75f) : s_sparkleArm;
                batch.FillRectangle(new RectangleF(cx - d, cy, px, px), c);
                batch.FillRectangle(new RectangleF(cx + d, cy, px, px), c);
                batch.FillRectangle(new RectangleF(cx, cy - d, px, px), c);
                batch.FillRectangle(new RectangleF(cx, cy + d, px, px), c);
            }

            batch.FillRectangle(new RectangleF(cx, cy, px, px), s_sparkleCore);
        }
    }
}
