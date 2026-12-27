// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;

namespace Carbon.Economy.Series;

/// <summary>
/// The rule of a series of paid attempts (ADR-197 D2): it ends when an attempt says so, when the next one cannot be paid,
/// or when the count is used up, whichever comes first. What was attempted stays attempted.
/// </summary>
public static class AttemptSeries
{
    /// <summary>Runs at most <paramref name="limit"/> attempts of <paramref name="step"/>.</summary>
    /// <typeparam name="TStep">What is attempted. A struct, so that the series allocates nothing.</typeparam>
    /// <param name="limit">Most attempts, at least 1.</param>
    /// <param name="step">The attempt.</param>
    /// <param name="attempts">Attempts made; 0 when the first one could not be paid.</param>
    /// <returns>Why the series ended.</returns>
    public static SeriesStop Run<TStep>(int limit, ref TStep step, out int attempts)
        where TStep : struct, ISeriesStep
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        for (attempts = 0; attempts < limit;)
        {
            SeriesStop shortage = step.Shortage();
            if (shortage != SeriesStop.None)
            {
                return shortage;
            }

            SeriesStop end = step.Attempt();
            attempts++;
            if (end != SeriesStop.None)
            {
                return end;
            }
        }

        return SeriesStop.CountUsed;
    }
}
