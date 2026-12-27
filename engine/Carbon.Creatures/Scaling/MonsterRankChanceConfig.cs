// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;

namespace Carbon.Creatures.Scaling;

/// <summary>
/// Chance of rolling one rank: <c>base + distance × t + night × (isNight ? 1 : 0)</c>, where <c>t</c> is the origin
/// distance over <see cref="MonsterRanksConfig.DistanceScale"/> clamped to <c>[0, 1]</c>.
/// </summary>
public sealed record MonsterRankChanceConfig
{
    /// <summary>Gets the rank this chance rolls.</summary>
    public MonsterRank Rank { get; init; }

    /// <summary>Gets the chance near the origin by day.</summary>
    public float Base { get; init; }

    /// <summary>Gets the chance added at full distance.</summary>
    public float Distance { get; init; }

    /// <summary>Gets the chance added at night.</summary>
    public float Night { get; init; }

    /// <summary>Evaluates the chance.</summary>
    /// <param name="distanceT">Normalized origin distance in <c>[0, 1]</c>.</param>
    /// <param name="isNight">Whether it is night.</param>
    /// <returns>The chance.</returns>
    public float Evaluate(float distanceT, bool isNight) => this.Base + (this.Distance * distanceT) + (isNight ? this.Night : 0f);
}
