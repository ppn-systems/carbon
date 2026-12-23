// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using Carbon.Progression.Achievements;

namespace Carbon.Desktop.Abstractions.World.Achievements;

/// <summary>An immutable picture of the local player's achievement progress (ADR-108).</summary>
/// <param name="Counters">Progress indexed by <c>AchievementCounter</c>.</param>
/// <param name="Earned">Ids of earned achievements.</param>
/// <param name="TitleId">The shown title; empty when none.</param>
public sealed record AchievementView(IReadOnlyList<uint> Counters, FrozenSet<string> Earned, string TitleId)
{
    /// <summary>The view before the first status.</summary>
    public static AchievementView Empty { get; } = new(Array.Empty<uint>(), FrozenSet<string>.Empty, string.Empty);

    /// <summary>Gets the progress of a counter.</summary>
    public uint Count(AchievementCounter counter) => (int)counter < this.Counters.Count ? this.Counters[(int)counter] : 0U;
}
