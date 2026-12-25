// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>How a river looks: the curve it follows, how wide it is and how far its banks reach.</summary>
internal static class RiverShape
{
    public const float HeadwaterHalfWidth = 1.25f;
    public const float MaxHalfWidth = 18f;
    public const float MaxBankScale = 2.6f;

    private const float BaseHalfWidth = 2.2f;
    private const float HalfWidthPerSqrtFlow = 1.7f;
    private const float MinPoolRadius = 6f;
    private const float MinBankScale = 0.85f;

    public static float CatmullRom(float p0, float p1, float p2, float p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * ((2f * p1) + ((p2 - p0) * t) + (((2f * p0) - (5f * p1) + (4f * p2) - p3) * t2) + (((3f * p1) - p0 - (3f * p2) + p3) * t3));
    }

    // Rivers widen downstream with the number of springs feeding them, and flare at the estuary.
    public static float HalfWidth(int flow, float mouth) =>
        MathF.Min((BaseHalfWidth + (HalfWidthPerSqrtFlow * MathF.Sqrt(Math.Max(flow, 1)))) * mouth, MaxHalfWidth);

    // Beyond the water's edge, distance is counted in bank widths, so the field keeps its old meaning
    // (<= RiverChannel is water, RiparianReach is the valley edge) and wide rivers keep natural banks.
    public static float BankScale(float halfWidth) =>
        Math.Clamp(halfWidth / WorldConstants.RiverChannel, MinBankScale, MaxBankScale);

    // A pool clearly wider than the river that fills it.
    public static float PoolRadius(int flow) => Math.Clamp(1.5f * HalfWidth(flow, 1f), MinPoolRadius, MaxHalfWidth);
}
