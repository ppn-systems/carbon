// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Rift;

/// <summary>The monsters of a run of tiers in <c>rift.json</c>.</summary>
public sealed record RiftBandEntry
{
    /// <summary>Gets or sets the species the rooms draw from.</summary>
    public IReadOnlyList<string> Monsters { get; set; } = [];

    /// <summary>Gets or sets the monsters in each of the three rooms.</summary>
    public int Count { get; set; }

    /// <summary>Gets or sets the boss species.</summary>
    public string Boss { get; set; } = string.Empty;

    /// <summary>Gets or sets the monsters beside the boss.</summary>
    public int BossEscort { get; set; }

    /// <summary>Gets or sets what the boss's health is multiplied by, to fit the clock of the run.</summary>
    public float HealthScale { get; set; } = 1f;
}
