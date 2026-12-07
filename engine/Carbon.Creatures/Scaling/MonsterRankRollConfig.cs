// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Entities;

namespace Carbon.Creatures.Scaling;

/// <summary>
/// One rank roll: each chance is tested in order on what is left of the roll, and <see cref="Fallback"/> wins when
/// none hits.
/// </summary>
public sealed class MonsterRankRollConfig
{
    /// <summary>Gets the chances, tested in order.</summary>
    public IReadOnlyList<MonsterRankChanceConfig> Chances { get; set; } = [];

    /// <summary>Gets the rank when no chance hits.</summary>
    public MonsterRank Fallback { get; set; }
}
