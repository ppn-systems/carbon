// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Tower;

/// <summary>Five floors of <c>tower.json</c>: their monster pool, boss and weekly milestone reward.</summary>
public sealed record TowerBandEntry
{
    /// <summary>Gets or sets the monster ids a wave is drawn from.</summary>
    public IReadOnlyList<string> Monsters { get; set; } = [];

    /// <summary>Gets or sets how many monsters an ordinary floor spawns.</summary>
    public int Count { get; set; }

    /// <summary>Gets or sets how many monsters join the boss on the band's last floor.</summary>
    public int BossEscort { get; set; }

    /// <summary>Gets or sets the monster id of the boss on the band's last floor.</summary>
    public string Boss { get; set; } = string.Empty;

    /// <summary>Gets or sets the gold paid for this milestone, once a week.</summary>
    public long Gold { get; set; }

    /// <summary>Gets or sets the items paid for this milestone, once a week.</summary>
    public IReadOnlyList<TowerRewardEntry> Items { get; set; } = [];

    /// <summary>Gets or sets what the boss's health is multiplied by, to fit the clock of the run.</summary>
    public float HealthScale { get; set; } = 1f;
}
