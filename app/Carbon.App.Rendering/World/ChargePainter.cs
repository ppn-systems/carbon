// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Composition.Passes;
using Carbon.App.Rendering.Effects;
using Carbon.App.Rendering.World.Structures;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.World;

/// <summary>
/// Paints a charge in the world, in whole art pixels and from its age alone: on the ground its warned circle and the
/// scorch after; over the light its fuse and sparks, then the flash, the ring, the flying stone and the smoke. Before it
/// is set down, its ghost on the aimed tile.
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

    /// <summary>Draws the charge not yet set down: its tile, the circle it will blast and itself, faintly.</summary>
    public static void DrawAim(GeometryBatch batch, in ChargeAim aim, float tileSize, bool plain)
    {
        Vector2 at = new((aim.TileX + 0.5f) * tileSize, (aim.TileY + 0.5f) * tileSize);
        ColorRgba fill = aim.IsRefused ? PlacementGhostRenderer.InvalidFill : PlacementGhostRenderer.ValidFill;
        ColorRgba border = aim.IsRefused ? PlacementGhostRenderer.InvalidBorder : PlacementGhostRenderer.ValidBorder;
        RectangleF tile = new(aim.TileX * tileSize, aim.TileY * tileSize, tileSize, tileSize);
        AttackTelegraphRenderer.DrawReach(batch, at, aim.ReachTiles * tileSize, border, plain);
        batch.FillRectangle(FootprintArt.Inset(tile, 2f), fill);
        batch.DrawRectangle(tile, s_ink.WithAlpha(150), 1f); // parts the border from pale ground
        batch.DrawRectangle(FootprintArt.Inset(tile, 1f), border, 1.6f);
        ChargeArt.Draw(batch, ChargeArt.Kind(aim.ReachTiles), at, glow: 0f, alpha: 0.75f);
        if (aim.IsRefused)
        {
            batch.DrawLine(new Vector2(tile.X + 5f, tile.Y + 5f), new Vector2(tile.X + tileSize - 5f, tile.Y + tileSize - 5f), border, 1.6f);
            batch.DrawLine(new Vector2(tile.X + tileSize - 5f, tile.Y + 5f), new Vector2(tile.X + 5f, tile.Y + tileSize - 5f), border, 1.6f);
        }
    }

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
            DrawShadow(batch, charge.At);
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
            // Three disks, each smaller and brighter, so that the flash has a heart and no hard rim.
            float left01 = 1f - (age / FlashSeconds);
            ColorRgba flash = new(255, 246, 214, 255);
            DrawDisk(batch, charge.At, radius * 0.85f, flash.WithAlphaFactor(0.22f * left01), flatten: 0.85f);
            DrawDisk(batch, charge.At, radius * 0.6f, flash.WithAlphaFactor(0.35f * left01), flatten: 0.85f);
            DrawDisk(batch, charge.At, radius * 0.34f, flash.WithAlphaFactor(0.7f * left01), flatten: 0.85f);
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
            lights.Add(new PointLight(charge.At, 52f * flicker, s_fuseLight, 0.5f, Coreless: true));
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
        Vector2 foot = charge.At;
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

    private static void DrawShadow(GeometryBatch batch, Vector2 ground)
    {
        float px = WildPixels.Of(batch);
        WildPixels.Box(batch, ground, 11f * px, 3f * px, s_ink.WithAlpha(110), px);
        WildPixels.Box(batch, ground, 7f * px, 5f * px, s_ink.WithAlpha(70), px);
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
        DrawDisk(batch, charge.At, radius * 0.42f, s_scorch.WithAlpha((byte)(95f * fade)), flatten: 0.72f);
        DrawDisk(batch, charge.At, radius * 0.24f, s_scorch.WithAlpha((byte)(85f * fade)), flatten: 0.72f);
        // A broken rim: blotches of soot of unequal size, and crumbs flung past them.
        for (int i = 0; i < 11; i++)
        {
            float angle = (i + (ChargeShape.Hash(charge.Number, i, 4) * 0.9f)) * (MathF.Tau / 11f);
            (float sin, float cos) = MathF.SinCos(angle);
            float far = radius * (0.34f + (ChargeShape.Hash(charge.Number, i, 5) * 0.16f));
            float size = radius * (0.07f + (ChargeShape.Hash(charge.Number, i, 21) * 0.1f));
            Vector2 at = charge.At + new Vector2(cos * far, sin * far * 0.72f);
            DrawDisk(batch, at, size, s_scorch.WithAlpha((byte)(80f * fade)), flatten: 0.7f);
            Vector2 crumb = charge.At + new Vector2(cos * far * 1.6f, sin * far * 1.6f * 0.72f);
            float side = px * (1f + (int)(ChargeShape.Hash(charge.Number, i, 22) * 2f));
            WildPixels.Box(batch, crumb, side, side, s_scorch.WithAlpha((byte)(110f * fade)), px);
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
            float far = radius * (0.25f + (0.75f * ChargeShape.Hash(charge.Number, i, 11))) * (0.35f + (0.65f * eased));
            float rise = feel.ReduceMotion ? 10f : 26f * eased * (0.5f + ChargeShape.Hash(charge.Number, i, 12));
            Vector2 at = charge.At + new Vector2(MathF.Cos(angle) * far, (MathF.Sin(angle) * far * 0.6f) - rise);
            float size = radius * (0.11f + (0.12f * ChargeShape.Hash(charge.Number, i, 13))) * (0.6f + (0.8f * eased));
            float alpha = MathF.Min(1f, age * 6f) * (1f - t) * (1f - (0.4f * t));
            int grey = 58 + (int)(34f * ChargeShape.Hash(charge.Number, i, 14));
            int heat = (int)(90f * MathF.Max(0f, 1f - (t * 7f)));
            ColorRgba body = new((byte)(grey + heat), (byte)(grey - 4 + (heat / 3)), (byte)(grey - 4), (byte)(150f * alpha));
            ColorRgba top = new((byte)(grey + 34 + (heat / 2)), (byte)(grey + 28 + (heat / 4)), (byte)(grey + 24), (byte)(95f * alpha));
            DrawDisk(batch, at, size, body);
            // Two smaller lumps at its sides, so that no puff is a plain round disk.
            DrawDisk(batch, at + new Vector2(size * 0.75f, size * 0.25f), size * 0.5f, body);
            DrawDisk(batch, at - new Vector2(size * 0.8f, -size * 0.1f), size * 0.38f, body);
            DrawDisk(batch, at - new Vector2(size * 0.18f, size * 0.3f), size * 0.55f, top);
        }
    }

    // Stone flung out: each flies an arc, lands, hops once and lies until it is gone.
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
            float side = px * (3f + (int)(ChargeShape.Hash(charge.Number, i, 19) * 3f));
            Vector2 at = ground - new Vector2(0f, height);
            if (height > 3f)
            {
                WildPixels.Box(batch, ground, side, px, s_ink.WithAlpha((byte)(90f * fade)), px);
            }

            DrawStone(batch, at, side, ChargeShape.Hash(charge.Number, i, 20), fade, px);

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

    // Two overlapping blocks with an ink edge and a lit corner: a lump of stone, no two quite alike.
    private static void DrawStone(GeometryBatch batch, Vector2 at, float side, float shade, float fade, float px)
    {
        int grey = 108 + (int)(60f * shade);
        byte alpha = (byte)(255f * fade);
        ColorRgba ink = s_ink.WithAlpha((byte)(190f * fade));
        Vector2 shift = new(shade < 0.5f ? px : -px, shade is > 0.25f and < 0.75f ? px : -px);
        WildPixels.Box(batch, at, side + (2f * px), side, ink, px);
        WildPixels.Box(batch, at, side, side + (2f * px), ink, px);
        WildPixels.Box(batch, at + shift, side + px, side - px, ink, px);
        ColorRgba face = new((byte)grey, (byte)(grey - 9), (byte)(grey - 18), alpha);
        WildPixels.Box(batch, at, side, side, face, px);
        WildPixels.Box(batch, at + shift, side - px, side - (2f * px), face, px);
        WildPixels.Box(batch, at - new Vector2(px * 0.5f, px * 0.5f), px, px, new ColorRgba((byte)(grey + 50), (byte)(grey + 42), (byte)(grey + 30), alpha), px);
    }
}
