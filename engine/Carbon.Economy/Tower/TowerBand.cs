// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Tower;

/// <summary>A validated band of five floors.</summary>
/// <param name="Monsters">Monster ids a wave is drawn from.</param>
/// <param name="Count">Monsters on an ordinary floor.</param>
/// <param name="BossEscort">Monsters beside the boss.</param>
/// <param name="Boss">Boss monster id.</param>
/// <param name="Gold">Milestone gold.</param>
/// <param name="Items">Milestone items.</param>
/// <param name="HealthScale">What the boss's health is multiplied by.</param>
public sealed record TowerBand(
    IReadOnlyList<string> Monsters,
    int Count,
    int BossEscort,
    string Boss,
    long Gold,
    IReadOnlyList<TowerReward> Items,
    float HealthScale);
