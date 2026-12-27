// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;

namespace Carbon.Economy.Series;

/// <summary>What a series repeats: one paid attempt at something (ADR-197).</summary>
public interface ISeriesStep
{
    /// <summary>Gets why the next attempt cannot be paid, or <see cref="SeriesStop.None"/> when it can. Spends nothing.</summary>
    SeriesStop Shortage();

    /// <summary>
    /// Pays for one attempt and makes it. Call only when <see cref="Shortage"/> said <see cref="SeriesStop.None"/>.
    /// Gives why the series ends with this attempt, or <see cref="SeriesStop.None"/> to go on.
    /// </summary>
    SeriesStop Attempt();
}
