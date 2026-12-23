// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Farming;

/// <summary>Growth as a function of time (ADR-103 D4, D5): a crop grows while its soil is wet, and never dies.</summary>
public static class CropGrowth
{
    /// <summary>
    /// Gets the seconds of growth at <paramref name="now"/>, at most <paramref name="growSeconds"/>. The soil is wet while
    /// watered and, under the open sky, while it rains. Times are UTC unix seconds.
    /// </summary>
    /// <param name="grown">Growth already counted at <paramref name="settled"/>.</param>
    /// <param name="settled">When <paramref name="grown"/> was counted.</param>
    /// <param name="wateredUntil">When the last watering dries.</param>
    /// <param name="now">The time asked for.</param>
    /// <param name="growSeconds">Growth that makes the crop ripe.</param>
    /// <param name="roofed">Whether a roof keeps rain off.</param>
    /// <param name="periodSeconds">Length of a weather period, or <c>0</c> where it never rains.</param>
    /// <param name="rainsIn">Whether it rains in a weather period (time divided by its length).</param>
    public static long GrownAt(
        long grown,
        long settled,
        long wateredUntil,
        long now,
        long growSeconds,
        bool roofed,
        long periodSeconds,
        Func<long, bool>? rainsIn)
    {
        if (grown >= growSeconds || now <= settled)
        {
            return Math.Min(grown, growSeconds);
        }

        long from = settled;
        if (wateredUntil > settled)
        {
            long wet = Math.Min(now, wateredUntil);
            grown += wet - settled;
            from = wet;
        }

        if (!roofed && periodSeconds > 0 && rainsIn is not null)
        {
            for (long period = from / periodSeconds; grown < growSeconds && period * periodSeconds < now; period++)
            {
                if (rainsIn(period))
                {
                    grown += Math.Min(now, (period + 1) * periodSeconds) - Math.Max(from, period * periodSeconds);
                }
            }
        }

        return Math.Min(grown, growSeconds);
    }
}
