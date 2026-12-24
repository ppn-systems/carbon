// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.LoadBots;

/// <summary>One reading of the server's resident memory.</summary>
/// <param name="Seconds">Time since the run began.</param>
/// <param name="Bytes">Resident memory.</param>
internal readonly record struct MemorySample(double Seconds, long Bytes);

/// <summary>
/// How far the server's memory moved after warm-up: the median of the last part of the measured time against the median
/// of its first part, so that one collection just before a reading does not decide the run.
/// </summary>
internal readonly record struct MemoryGrowth(long BaselineBytes, long FinalBytes)
{
    /// <summary>The growth a run may show; more fails it.</summary>
    public const double Limit = 0.20;

    /// <summary>Each median covers this share of the measured time.</summary>
    private const double Window = 0.20;

    public double Ratio => (double)(this.FinalBytes - this.BaselineBytes) / this.BaselineBytes;

    public bool IsOverLimit => this.Ratio > Limit;

    /// <summary>Returns <see langword="null"/> when no reading falls after the warm-up.</summary>
    public static MemoryGrowth? Measure(IReadOnlyList<MemorySample> samples, double warmupSeconds, double endSeconds)
    {
        double window = (endSeconds - warmupSeconds) * Window;
        List<long> first = [];
        List<long> last = [];
        for (int i = 0; i < samples.Count; i++)
        {
            MemorySample sample = samples[i];
            if (sample.Seconds < warmupSeconds || sample.Bytes <= 0)
            {
                continue;
            }

            if (sample.Seconds <= warmupSeconds + window)
            {
                first.Add(sample.Bytes);
            }

            if (sample.Seconds >= endSeconds - window)
            {
                last.Add(sample.Bytes);
            }
        }

        return first.Count == 0 || last.Count == 0 ? null : new MemoryGrowth(Median(first), Median(last));
    }

    private static long Median(List<long> values)
    {
        values.Sort();
        return values[values.Count / 2];
    }
}
