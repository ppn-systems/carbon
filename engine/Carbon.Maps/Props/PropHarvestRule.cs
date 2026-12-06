// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Props;

/// <summary>
/// What breaking one prop type yields, from the <c>harvest</c> table of <c>props.json</c> (<see cref="PropHarvestTable"/>).
/// Item codes resolve against <c>items.json</c> on the server.
/// </summary>
/// <param name="ItemCode">Code of the dropped item.</param>
/// <param name="Quantity">
/// How many drop. 0 for trees: a felled tree's yield comes from the growth stages in <c>props.json</c> <c>trees</c> (ADR-040).
/// </param>
/// <param name="Xp">Harvest XP for breaking the prop (for trees, felling a mature one).</param>
/// <param name="BonusItemCode">Code of the optional bonus item, or <see langword="null"/> for none.</param>
/// <param name="BonusChance">Chance in (0, 1] that the bonus drops; 0 when there is none.</param>
/// <param name="BonusQuantity">How many bonus items drop.</param>
public readonly record struct PropHarvestRule(
    string ItemCode,
    int Quantity,
    uint Xp,
    string? BonusItemCode,
    float BonusChance,
    int BonusQuantity);
