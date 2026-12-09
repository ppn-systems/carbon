// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Enchanting;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.VectorArt.Items;

/// <summary>
/// The enchant aura (prompt #19, replaces the ADR-052 slot glint): a crisp one-pixel outline that hugs the item's own
/// silhouette in the dominant category colour, lit by a bright spot that orbits the silhouette, plus rune motes that
/// circle the item (behind it on the far side, in front on the near side). It surrounds the item and never recolours
/// it, so it reads apart from the forge sheen. The same code draws inventory icons and held weapons; nothing allocates.
/// </summary>
internal static class EnchantAura
{
    // Visual angular rates in radians per second: the light around the outline, and the mote orbit.
    private const float LightTurnRadians = 2.4f;
    private const float MoteTurnRadians = 1.3f;

    /// <summary>
    /// Draws the outline (and, at high quality with three or more lines, a faint outer halo) and the far-side motes.
    /// Call before the item itself; the item then covers the silhouette copies except a <paramref name="px"/> rim.
    /// </summary>
    /// <param name="batch">Geometry batch.</param>
    /// <param name="item">Item art.</param>
    /// <param name="center">Item centre.</param>
    /// <param name="scale">Design units to pixels (or world units).</param>
    /// <param name="rotationRad">Item rotation.</param>
    /// <param name="glow">Line count and dominant category.</param>
    /// <param name="px">One pixel in the batch's units (the outline width and mote block).</param>
    /// <param name="orbit">Mote orbit radii.</param>
    /// <param name="time">Animation clock in seconds.</param>
    /// <param name="quality">Graphics quality (Low: a still outline, no motes).</param>
    public static void DrawBehind(
        GeometryBatch batch,
        CompiledItemVectorArt item,
        Vector2 center,
        float scale,
        float rotationRad,
        EnchantGlow glow,
        float px,
        Vector2 orbit,
        float time,
        GraphicsQuality quality)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(item);
        if (glow.Lines == 0)
        {
            return;
        }

        ColorRgba aura = EnchantAuraStyles.GetColour(glow.Kind, time);
        float intensity = EnchantAuraStyles.GetIntensity(glow.Lines);
        if (quality == GraphicsQuality.High && glow.Lines >= 3)
        {
            ItemArtTint halo = ItemArtTint.Silhouette(aura.WithAlphaFactor(0.2f * intensity));
            for (int d = 0; d < 8; d++)
            {
                (float ox, float oy) = Direction(d, 8);
                VectorRigRenderer.DrawItemShapes(batch, item, center + new Vector2(ox * 2f * px, oy * 2f * px), scale, rotationRad, in halo);
            }
        }

        int directions = quality == GraphicsQuality.Low ? 4 : 8;
        ColorRgba core = EnchantAuraStyles.Core(aura);
        for (int d = 0; d < directions; d++)
        {
            (float ox, float oy) = Direction(d, directions);
            float angle = MathF.Atan2(oy, ox);
            float light = quality == GraphicsQuality.Low ? 0.35f : MathF.Pow(MathF.Max(0f, MathF.Cos(angle - (time * LightTurnRadians))), 2f);
            ColorRgba c = Lerp(aura, core, light * 0.7f).WithAlphaFactor(intensity * (0.55f + (0.45f * light)));
            ItemArtTint rim = ItemArtTint.Silhouette(c);
            VectorRigRenderer.DrawItemShapes(batch, item, center + new Vector2(ox * px, oy * px), scale, rotationRad, in rim);
        }

        DrawMotes(batch, center, orbit, glow, aura, px, time, quality, front: false);
    }

    /// <summary>Draws the near-side motes. Call after the item.</summary>
    /// <param name="batch">Geometry batch.</param>
    /// <param name="center">Item centre.</param>
    /// <param name="glow">Line count and dominant category.</param>
    /// <param name="px">One pixel in the batch's units.</param>
    /// <param name="orbit">Mote orbit radii.</param>
    /// <param name="time">Animation clock in seconds.</param>
    /// <param name="quality">Graphics quality.</param>
    public static void DrawInFront(GeometryBatch batch, Vector2 center, EnchantGlow glow, float px, Vector2 orbit, float time, GraphicsQuality quality)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (glow.Lines == 0)
        {
            return;
        }

        DrawMotes(batch, center, orbit, glow, EnchantAuraStyles.GetColour(glow.Kind, time), px, time, quality, front: true);
    }

    /// <summary>Draws a one-off burst in the aura colour (an enchant that just landed): a ring of motes flying out.</summary>
    /// <param name="batch">Geometry batch.</param>
    /// <param name="center">Burst centre.</param>
    /// <param name="aura">Aura colour.</param>
    /// <param name="px">One pixel in the batch's units.</param>
    /// <param name="radius">Final radius.</param>
    /// <param name="progress">Burst progress <c>0..1</c>.</param>
    public static void DrawBurst(GeometryBatch batch, Vector2 center, ColorRgba aura, float px, float radius, float progress)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (progress is <= 0f or >= 1f)
        {
            return;
        }

        float eased = 1f - ((1f - progress) * (1f - progress));
        float fade = 1f - progress;
        ColorRgba core = EnchantAuraStyles.Core(aura);
        const int Sparks = 12;
        for (int i = 0; i < Sparks; i++)
        {
            float a = (i * MathF.Tau / Sparks) + (progress * 0.8f);
            float r = radius * eased * (i % 2 == 0 ? 1f : 0.78f);
            Vector2 at = center + new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r);
            Block(batch, at, px, core.WithAlphaFactor(fade));
            Block(batch, at - new Vector2(MathF.Cos(a) * px, MathF.Sin(a) * px), px, aura.WithAlphaFactor(fade * 0.7f));
        }

        // An expanding one-pixel ring of the aura colour.
        batch.DrawCircle(center, MathF.Max(px, radius * eased * 0.9f), aura.WithAlphaFactor(fade * 0.8f), 24, px);
    }

    private static void DrawMotes(GeometryBatch batch, Vector2 center, Vector2 orbit, EnchantGlow glow, ColorRgba aura, float px, float time, GraphicsQuality quality, bool front)
    {
        if (quality == GraphicsQuality.Low)
        {
            return;
        }

        int motes = EnchantAuraStyles.GetMoteCount(glow.Lines);
        ColorRgba core = EnchantAuraStyles.Core(aura);
        for (int i = 0; i < motes; i++)
        {
            float a = (time * MoteTurnRadians) + (i * MathF.Tau / motes);
            float sin = MathF.Sin(a);
            if ((sin > 0f) != front)
            {
                continue;
            }

            float bob = MathF.Sin((time * 3.1f) + (i * 1.7f)) * px;
            Vector2 at = center + new Vector2(MathF.Cos(a) * orbit.X, (sin * orbit.Y) + bob);
            if (!front)
            {
                Block(batch, at, px, aura.WithAlphaFactor(0.45f));
                continue;
            }

            // A near-side mote is a tiny rune: a bright core with arms that flicker on and off.
            Block(batch, at, px, core);
            if (MathF.Sin((time * 4.2f) + (i * 2.3f)) > -0.3f)
            {
                ColorRgba arm = aura.WithAlphaFactor(0.85f);
                Block(batch, at + new Vector2(px, 0f), px, arm);
                Block(batch, at - new Vector2(px, 0f), px, arm);
                Block(batch, at + new Vector2(0f, px), px, arm);
                Block(batch, at - new Vector2(0f, px), px, arm);
            }
        }
    }

    private static (float X, float Y) Direction(int index, int count) => count == 4
        ? (index switch { 0 => (1f, 0f), 1 => (0f, 1f), 2 => (-1f, 0f), _ => (0f, -1f) })
        : (index switch { 0 => (1f, 0f), 1 => (1f, 1f), 2 => (0f, 1f), 3 => (-1f, 1f), 4 => (-1f, 0f), 5 => (-1f, -1f), 6 => (0f, -1f), _ => (1f, -1f) });

    private static void Block(GeometryBatch batch, Vector2 at, float px, ColorRgba color) =>
        batch.FillRectangle(new RectangleF(MathF.Floor(at.X / px) * px, MathF.Floor(at.Y / px) * px, px, px), color);

    private static ColorRgba Lerp(ColorRgba a, ColorRgba b, float t) => new(
        (byte)(a.R + ((b.R - a.R) * t)),
        (byte)(a.G + ((b.G - a.G) * t)),
        (byte)(a.B + ((b.B - a.B) * t)),
        a.A);
}
