// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.LoadBots;

/// <summary>What the measured ticks cost, in milliseconds.</summary>
/// <param name="Count">Ticks measured.</param>
/// <param name="P50">Median.</param>
/// <param name="P99">99th percentile.</param>
/// <param name="Max">Slowest tick.</param>
/// <param name="Overruns">Ticks longer than the tick interval.</param>
/// <param name="PerSecond">Ticks run per second of wall time; below the tick rate, ticks were lost.</param>
internal readonly record struct TickTimes(int Count, double P50, double P99, double Max, int Overruns, double PerSecond)
{
    public static TickTimes From(IReadOnlyList<double> milliseconds, double intervalMilliseconds, double elapsedSeconds)
    {
        if (milliseconds.Count == 0)
        {
            return default;
        }

        double[] sorted = [.. milliseconds];
        Array.Sort(sorted);
        int overruns = 0;
        for (int i = sorted.Length - 1; i >= 0 && sorted[i] > intervalMilliseconds; i--)
        {
            overruns++;
        }

        return new TickTimes(
            sorted.Length,
            Percentile(sorted, 50),
            Percentile(sorted, 99),
            sorted[^1],
            overruns,
            elapsedSeconds > 0d ? sorted.Length / elapsedSeconds : 0d);
    }

    /// <summary>Nearest rank: the smallest value that <paramref name="percent"/> of the values do not exceed.</summary>
    private static double Percentile(double[] sorted, int percent) =>
        sorted[Math.Max(0, (int)Math.Ceiling(sorted.Length * percent / 100d) - 1)];
}
