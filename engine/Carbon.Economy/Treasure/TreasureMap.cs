// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Immutable;

namespace Carbon.Economy.Treasure;

/// <summary>A compiled map tier. <see cref="Tier"/> starts at 1.</summary>
public sealed record TreasureMap(
    byte Tier,
    uint ItemId,
    int MinLevel,
    long MinGold,
    long MaxGold,
    int MaterialRolls,
    ImmutableArray<TreasureMaterial> Materials,
    float ScrollChance,
    uint ScrollItemId,
    float NextMapChance);
