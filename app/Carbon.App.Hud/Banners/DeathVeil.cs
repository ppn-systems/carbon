// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Hud.Banners;

/// <summary>
/// The veil over the world of the dead: a blue-violet shade with a soft clear ellipse of
/// <see cref="ClearTilesWide"/> by <see cref="ClearTilesHigh"/> tiles around the body, so the fall is seen.
/// </summary>
internal static class DeathVeil
{
    public const byte Alpha = 110;

    /// <summary>The shade where the life ended: deeper, the world seen through it for the last time as the living.</summary>
    public const byte FinalAlpha = 165;
    public const float ClearTilesWide = 5f;
    public const float ClearTilesHigh = 3.5f;

    private const int Segments = 48;

    // Where the soft edge of the clearing ends, in clear radii.
    private const float Edge = 1.45f;

    /// <summary>The shade of a death under the ground.</summary>
    public const byte DeepAlpha = 215;

    /// <summary>Seconds of the fall in which the light shrinks to the hero alone, under the ground.</summary>
    public const float ShrinkSeconds = 1f;

    /// <summary>Seconds it stays on them.</summary>
    public const float LingerSeconds = 0.5f;

    /// <summary>Seconds in which it then goes out.</summary>
    public const float LightOutSeconds = 1.5f;

    // The clearing about the hero alone, as a share of the clearing above ground.
    private const float HeroAlone = 0.4f;

    // How much wider than the clearing the veil begins to close from.
    private const float ClosesFrom = 4f;

    private static readonly ColorRgba s_deepShade = new(6, 7, 18, DeepAlpha);
    private static readonly ColorRgba s_shade = new(18, 22, 40, Alpha);
    private static readonly ColorRgba s_finalShade = new(14, 10, 30, FinalAlpha);

    /// <summary>Draws the veil clear around <paramref name="body"/> for a tile of <paramref name="tile"/> canvas units.</summary>
    public static void Draw(
        GeometryBatch batch,
        int viewportWidth,
        int viewportHeight,
        Vector2 body,
        float tile,
        float opacity,
        bool final = false,
        UnderworldMood mood = default,
        float age = 0f)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (opacity <= 0f)
        {
            return;
        }

        bool deep = !mood.IsNeutral;
        ColorRgba shade = (deep ? s_deepShade : final ? s_finalShade : s_shade).WithAlphaFactor(opacity);
        ColorRgba clear = shade.WithAlphaFactor(0f);
        Vector2 radius = new(ClearTilesWide * tile * 0.5f, ClearTilesHigh * tile * 0.5f);
        ColorRgba middle = clear;
        if (deep)
        {
            // Under the ground the light closes in on the hero alone, stays there a moment and goes out.
            float closed = mood.StillMotion ? 1f : Math.Clamp(age / ShrinkSeconds, 0f, 1f);
            float left = (1f - closed) * (1f - closed);
            radius *= HeroAlone + ((ClosesFrom - HeroAlone) * left);
            middle = shade.WithAlphaFactor(Math.Clamp((age - ShrinkSeconds - LingerSeconds) / LightOutSeconds, 0f, 1f));
        }

        // Far enough to cover every corner of the screen from anywhere inside it.
        float reach = (viewportWidth + viewportHeight) * 1.5f;
        Vector2 way = Vector2.UnitX;
        for (int i = 1; i <= Segments; i++)
        {
            (float sin, float cos) = MathF.SinCos(i * MathF.Tau / Segments);
            Vector2 next = new(cos, sin);
            Vector2 innerA = body + (way * radius);
            Vector2 innerB = body + (next * radius);
            Vector2 edgeA = body + (way * radius * Edge);
            Vector2 edgeB = body + (next * radius * Edge);
            batch.FillTriangle(innerA, edgeA, edgeB, middle, shade, shade);
            batch.FillTriangle(innerA, edgeB, innerB, middle, shade, middle);
            if (middle.A > 0)
            {
                batch.FillTriangle(body, innerA, innerB, middle, middle, middle);
            }
            batch.FillTriangle(edgeA, body + (way * reach), body + (next * reach), shade, shade, shade);
            batch.FillTriangle(edgeA, body + (next * reach), edgeB, shade, shade, shade);
            way = next;
        }
    }
}
