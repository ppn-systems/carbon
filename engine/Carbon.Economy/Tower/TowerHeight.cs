// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Tower;

/// <summary>What changes with the height, from one floor on up to the next entry's.</summary>
/// <param name="FromFloor">First floor it holds for.</param>
/// <param name="Monsters">Monsters on a floor without a boss.</param>
/// <param name="Escort">Monsters beside a boss.</param>
/// <param name="Gold">Gold of a floor passed for the first time.</param>
/// <param name="ChestGold">Gold on top in the chest of a fifth floor.</param>
/// <param name="Bag">The bag a fifth floor pays.</param>
/// <param name="GemBag">The gem bag a tenth floor pays besides.</param>
public sealed record TowerHeight(
    int FromFloor,
    int Monsters,
    int Escort,
    long Gold,
    long ChestGold,
    uint Bag,
    uint GemBag);
