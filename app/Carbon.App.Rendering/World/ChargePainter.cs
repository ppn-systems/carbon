// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Effects;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.World;

/// <summary>What a charge is allowed to do to the eyes, from the settings and the quality.</summary>
internal readonly record struct ChargeFeel(bool ReduceFlashes, bool ReduceMotion, bool Plain);

/// <summary>
/// Paints a charge in the world, in whole art pixels and from its age alone: on the ground its warned circle and the
/// scorch after; over the light its throw, fuse and sparks, then the flash, the ring, the flying stone and the smoke.
/// Allocation-free.
/// </summary>
internal static class ChargePainter
{
    private const float FlashSeconds = 0.1f;
    private const float RingSeconds = 0.28f;
    private const float StoneSeconds = 2.2f;
    private const float SmokeFrom = 0.12f;
    private const float SmokeSeconds = 2.8f;
    private const float ScorchSeconds = 3.9f;
    private const float BlastLightSeconds = 0.75f;
    private const int SmokePuffs = 11;
    private const int RingSides = 72;

    private static readonly ColorRgba s_scorch = new(14, 10, 10, 255);
    private static readonly ColorRgba s_fireLight = new(255, 168, 78, 255);
    private static readonly ColorRgba s_fuseLight = new(255, 190, 110, 255);
    private static readonly ColorRgba s_spark = new(255, 236, 150, 255);
    private static readonly ColorRgba s_sparkHot = new(255, 255, 240, 255);
    private static readonly ColorRgba s_sparkDim = new(255, 140, 40, 255);
    private static readonly ColorRgba s_ink = new(18, 14, 16, 255);

    /// <summary>Draws what lies on the ground, under the figures.</summary>
    public static void DrawGround(GeometryBatch batch, in ChargeView charge, float tileSize, float time, ChargeFeel feel)
    {
        float left = charge.SecondsToBlast;
        float radius = charge.ReachTiles * tileSize;
        if (left > 0f)
        {
            float fill = Math.Clamp(charge.Age / MathF.Max(0.1f, charge.FuseSeconds), 0f, 1f);
            Effects.AttackTelegraphRenderer.DrawDanger(
                batch, charge.At, radius, fill, feel.ReduceMotion ? 0f : time * 12f, feel.Plain, left <= ChargeShape.LastSeconds);
            DrawShadow(batch, ChargeShape.Ground(charge.From, charge.At, charge.Age), ChargeShape.Height(charge.From, charge.At, charge.Age));
            return;
        }

        DrawScorch(batch, in charge, radius, -left);
    }

    /// <summary>Draws what stands and flies, over the lit world.</summary>
    public static void DrawOver(GeometryBatch batch, in ChargeView charge, float tileSize, ChargeFeel feel)
    {
        float left = charge.SecondsToBlast;
        if (left > 0f)
        {
            DrawBurning(batch, in charge, feel);
            return;
        }

        float age = -left;
        float radius = charge.ReachTiles * tileSize;
        if (age < FlashSeconds && !feel.ReduceFlashes)
        {
            DrawDisk(batch, charge.At, radius * 0.9f, new ColorRgba(255, 246, 214, 255).WithAlphaFactor(0.85f * (1f - (age / FlashSeconds))));
        }

        if (age < RingSeconds && !feel.ReduceMotion)
        {
            DrawRing(batch, charge.At, radius, age / RingSeconds);
        }

        if (age > SmokeFrom && age < SmokeSeconds)
        {
            DrawSmoke(batch, in charge, radius, age - SmokeFrom, feel);
        }

        if (age < StoneSeconds && !feel.ReduceMotion)
        {
            DrawStones(batch, in charge, radius, age, feel);
        }
    }

    /// <summary>Adds the light of the fuse, or of the blast on the walls around.</summary>
    public static void Collect(List<PointLight> lights, in ChargeView charge, float tileSize, ChargeFeel feel)
    {
        float left = charge.SecondsToBlast;
        if (left > 0f)
        {
            float flicker = feel.ReduceFlashes || feel.ReduceMotion ? 1f : 0.8f + (0.35f * Flare(in charge));
            Vector2 at = ChargeShape.Ground(charge.From, charge.At, charge.Age);
            lights.Add(new PointLight(at, 52f * flicker, s_fuseLight, 0.5f, Coreless: true));
            return;
        }

        float age = -left;
        if (age < BlastLightSeconds && EffectLights.Allowed(feel.Plain, feel.ReduceFlashes))
        {
            float fade = 1f - (age / BlastLightSeconds);
            float radius = charge.ReachTiles * tileSize;
            lights.Add(new PointLight(charge.At, radius * 4.5f, s_fireLight, fade));
            lights.Add(new PointLight(charge.At, radius * 2f, s_fireLight, fade * fade));
        }
    }

    // 1 at the top of a flare of the fuse, 0 between two.
    private static float Flare(in ChargeView charge)
    {
        float phase = ChargeShape.Flares(charge.Age, charge.FuseSeconds);
        return MathF.Max(0f, MathF.Cos(phase * MathF.Tau));
    }

    private static void DrawBurning(GeometryBatch batch, in ChargeView charge, ChargeFeel feel)
    {
        float px = WildPixels.Of(batch);
        int kind = ChargeArt.Kind(charge.ReachTiles);
        Vector2 foot = ChargeShape.Ground(charge.From, charge.At, charge.Age) -
            new Vector2(0f, ChargeShape.Height(charge.From, charge.At, charge.Age));
        float flare = feel.ReduceFlashes ? 0f : Flare(in charge);
        float near = 1f - Math.Clamp(charge.SecondsToBlast / ChargeShape.LastSeconds, 0f, 1f);

        // It swells and glows as the fuse runs out: a pulse, or a steady wash where flashes are reduced.
        float glow = feel.ReduceFlashes ? 0.35f * near : near * (0.2f + (0.6f * flare));
        ChargeArt.Draw(batch, kind, foot, glow);

        Vector2 tip = WildPixels.Snap(foot + (ChargeArt.FuseTip(kind) * px), px);
        float burnt = Math.Clamp(charge.Age / MathF.Max(0.1f, charge.FuseSeconds), 0f, 1f);
        DrawSparks(batch, tip, in charge, burnt, flare, feel, px);
    }

    // A star at the tip of the cord, and sparks flying off it: more of them, and farther, as the fuse runs down.
    private static void DrawSparks(GeometryBatch batch, Vector2 tip, in ChargeView charge, float burnt, float flare, ChargeFeel feel, float px)
    {
        int arm = flare > 0.5f ? 3 : 2;
        WildPixels.Box(batch, tip, ((arm * 2) + 1) * px, px, s_sparkDim, px);
        WildPixels.Box(batch, tip, px, ((arm * 2) + 1) * px, s_sparkDim, px);
        WildPixels.Box(batch, tip, 3f * px, 3f * px, s_spark, px);
        WildPixels.Box(batch, tip, px, px, s_sparkHot, px);
        if (feel.ReduceMotion)
        {
            return;
        }

        int count = 4 + (int)(burnt * 10f);
        float rate = 2.5f + (burnt * 4f);
        for (int i = 0; i < count; i++)
        {
            float cycle = (charge.Age * rate) + ChargeShape.Hash(charge.Number, i, 1);
            float life = cycle - MathF.Floor(cycle);
            int turn = (int)cycle;
            float angle = (-MathF.PI * 0.5f) + ((ChargeShape.Hash(charge.Number + (uint)turn, i, 2) - 0.5f) * 3.4f);
            float reach = (6f + (ChargeShape.Hash(charge.Number + (uint)turn, i, 3) * (8f + (burnt * 14f)))) * px * 0.7f;
            (float sin, float cos) = MathF.SinCos(angle);
            Vector2 at = tip + new Vector2(cos * reach * life, (sin * reach * life) + (life * life * 9f * px));
            ColorRgba color = life < 0.35f ? s_sparkHot : life < 0.7f ? s_spark : s_sparkDim;
            WildPixels.Box(batch, at, px, px, color, px);
        }
    }

    private static void DrawShadow(GeometryBatch batch, Vector2 ground, float height)
    {
        float px = WildPixels.Of(batch);
        float small = 1f - Math.Clamp(height / 70f, 0f, 0.6f);
        WildPixels.Box(batch, ground, 11f * px * small, 3f * px * small, s_ink.WithAlpha(110), px);
        WildPixels.Box(batch, ground, 7f * px * small, 5f * px * small, s_ink.WithAlpha(70), px);
    }

    // Burnt ground under the blast: a dark heart, ragged rays and crumbs, gone after a while.
    private static void DrawScorch(GeometryBatch batch, in ChargeView charge, float radius, float age)
    {
        if (age >= ScorchSeconds)
        {
            return;
        }

        float px = WildPixels.Of(batch);
        float fade = age < 2f ? 1f : 1f - ((age - 2f) / (ScorchSeconds - 2f));
        DrawDisk(batch, charge.At, radius * 0.42f, s_scorch.WithAlpha((byte)(150f * fade)), flatten: 0.72f);
        DrawDisk(batch, charge.At, radius * 0.24f, s_scorch.WithAlpha((byte)(110f * fade)), flatten: 0.72f);
        for (int i = 0; i < 16; i++)
        {
            float angle = (i + (ChargeShape.Hash(charge.Number, i, 4) * 0.8f)) * (MathF.Tau / 16f);
            (float sin, float cos) = MathF.SinCos(angle);
            float end = radius * (0.5f + (ChargeShape.Hash(charge.Number, i, 5) * 0.4f));
            for (float d = radius * 0.38f; d < end; d += px * 2f)
            {
                Vector2 at = charge.At + new Vector2(cos * d, sin * d * 0.72f);
                float side = d < radius * 0.52f ? 3f * px : 2f * px;
                WildPixels.Box(batch, at, side, side, s_scorch.WithAlpha((byte)(120f * fade)), px);
            }
        }

        // Embers that still glow in the burnt earth.
        if (age < 2.4f)
        {
            for (int i = 0; i < 9; i++)
            {
                float angle = ChargeShape.Hash(charge.Number, i, 6) * MathF.Tau;
                float far = ChargeShape.Hash(charge.Number, i, 7) * radius * 0.4f;
                float glow = (1f - (age / 2.4f)) * ChargeShape.Hash(charge.Number, i, 8);
                Vector2 at = charge.At + new Vector2(MathF.Cos(angle) * far, MathF.Sin(angle) * far * 0.72f);
                WildPixels.Box(batch, at, px, px, s_sparkDim.WithAlpha((byte)(255f * glow)), px);
            }
        }
    }

    private static void DrawDisk(GeometryBatch batch, Vector2 centre, float radius, ColorRgba color, float flatten = 1f)
    {
        float px = WildPixels.Of(batch);
        float step = px * 2f;
        float tall = radius * flatten;
        Vector2 at = WildPixels.Snap(centre, px);
        int rows = (int)MathF.Ceiling(tall / step);
        for (int row = -rows; row < rows; row++)
        {
            float y = (row + 0.5f) * step;
            float share = y / tall;
            if (MathF.Abs(share) >= 1f)
            {
                continue;
            }

            float half = MathF.Round(radius * MathF.Sqrt(1f - (share * share)) / px) * px;
            batch.FillRectangle(new RectangleF(at.X - half, at.Y + (row * step), half * 2f, step), color);
        }
    }

    // The front of the blast: a ring of cells that runs past the reach and thins.
    private static void DrawRing(GeometryBatch batch, Vector2 centre, float radius, float age)
    {
        float px = WildPixels.Of(batch);
        float eased = 1f - ((1f - age) * (1f - age));
        float r = radius * float.Lerp(0.3f, 1.2f, eased);
        float side = px * (age < 0.5f ? 4f : 2f);
        ColorRgba color = new ColorRgba(255, 240, 200, 255).WithAlphaFactor(1f - (age * age));
        for (int i = 0; i < RingSides; i++)
        {
            if (age > 0.6f && (i & 1) != 0)
            {
                continue;
            }

            (float sin, float cos) = MathF.SinCos(i * (MathF.Tau / RingSides));
            WildPixels.Box(batch, centre + new Vector2(cos * r, sin * r * 0.8f), side, side, color, px);
        }
    }

    // Puffs that roll out, rise, swell and thin: each a lumpy disk with a lit top.
    private static void DrawSmoke(GeometryBatch batch, in ChargeView charge, float radius, float age, ChargeFeel feel)
    {
        float lasts = SmokeSeconds - SmokeFrom;
        for (int i = 0; i < SmokePuffs; i++)
        {
            float life = lasts * (0.6f + (0.4f * ChargeShape.Hash(charge.Number, i, 9)));
            if (age >= life)
            {
                continue;
            }

            float t = age / life;
            float eased = 1f - ((1f - t) * (1f - t) * (1f - t));
            float angle = (i + (ChargeShape.Hash(charge.Number, i, 10) * 0.7f)) * (MathF.Tau / SmokePuffs);
            float far = radius * (0.2f + (0.55f * ChargeShape.Hash(charge.Number, i, 11))) * (0.35f + (0.65f * eased));
            float rise = feel.ReduceMotion ? 10f : 26f * eased * (0.5f + ChargeShape.Hash(charge.Number, i, 12));
            Vector2 at = charge.At + new Vector2(MathF.Cos(angle) * far, (MathF.Sin(angle) * far * 0.6f) - rise);
            float size = radius * (0.14f + (0.12f * ChargeShape.Hash(charge.Number, i, 13))) * (0.6f + (0.7f * eased));
            float alpha = MathF.Min(1f, age * 6f) * (1f - (t * t));
            byte grey = (byte)(52 + (int)(28f * ChargeShape.Hash(charge.Number, i, 14)));
            DrawDisk(batch, at, size, new ColorRgba(grey, (byte)(grey - 4), (byte)(grey - 2), (byte)(170f * alpha)));
            DrawDisk(batch, at - new Vector2(size * 0.18f, size * 0.3f), size * 0.55f,
                new ColorRgba((byte)(grey + 44), (byte)(grey + 36), (byte)(grey + 32), (byte)(120f * alpha)));
        }
    }

    // Stone thrown out: each flies an arc, lands, hops once and lies until it is gone.
    private static void DrawStones(GeometryBatch batch, in ChargeView charge, float radius, float age, ChargeFeel feel)
    {
        float px = WildPixels.Of(batch);
        int count = feel.Plain ? 10 : 12 + (int)(charge.ReachTiles * 6f);
        bool ember = ChargeArt.Kind(charge.ReachTiles) == 2;
        for (int i = 0; i < count; i++)
        {
            float flight = 0.3f + (0.4f * ChargeShape.Hash(charge.Number, i, 15));
            float angle = (i + ChargeShape.Hash(charge.Number, i, 16)) * (MathF.Tau / count);
            float far = radius * (0.55f + (0.75f * ChargeShape.Hash(charge.Number, i, 17)));
            float high = 20f + (46f * ChargeShape.Hash(charge.Number, i, 18));
            float t = Math.Clamp(age / flight, 0f, 1f);
            float over = far * t;
            float height = 4f * t * (1f - t) * high;
            if (age > flight)
            {
                float hop = Math.Clamp((age - flight) / 0.18f, 0f, 1f);
                over += 5f * hop;
                height = 4f * hop * (1f - hop) * 7f;
            }

            (float sin, float cos) = MathF.SinCos(angle);
            Vector2 ground = charge.At + new Vector2(cos * over, sin * over * 0.7f);
            float fade = age < StoneSeconds - 0.6f ? 1f : (StoneSeconds - age) / 0.6f;
            float side = px * (2f + (int)(ChargeShape.Hash(charge.Number, i, 19) * 3f));
            Vector2 at = ground - new Vector2(0f, height);
            if (height > 3f)
            {
                WildPixels.Box(batch, ground, side, px, s_ink.WithAlpha((byte)(90f * fade)), px);
            }

            byte grey = (byte)(98 + (int)(70f * ChargeShape.Hash(charge.Number, i, 20)));
            WildPixels.Box(batch, at, side + (2f * px), side + (2f * px), s_ink.WithAlpha((byte)(255f * fade)), px);
            WildPixels.Box(batch, at, side, side, new ColorRgba(grey, (byte)(grey - 8), (byte)(grey - 14), (byte)(255f * fade)), px);

            // Some leave red hot and trail sparks; an ember charge makes more of them.
            if (age < flight && i % (ember ? 2 : 4) == 0)
            {
                WildPixels.Box(batch, at, px * 2f, px * 2f, s_sparkDim, px);
                float back = MathF.Max(0f, t - 0.12f);
                Vector2 tail = charge.At + new Vector2(cos * far * back, (sin * far * back * 0.7f) - (4f * back * (1f - back) * high));
                WildPixels.Box(batch, tail, px, px, s_spark, px);
            }
        }
    }
}
