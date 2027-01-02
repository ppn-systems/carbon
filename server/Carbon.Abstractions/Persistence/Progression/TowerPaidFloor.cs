// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Persistence.Progression;

/// <summary>A floor that was passed for the first time and what it pays.</summary>
/// <param name="Floor">The floor.</param>
/// <param name="Pay">Its gold and items, as what waits; the highest floor is not set.</param>
public readonly record struct TowerPaidFloor(int Floor, TowerProgressRecord Pay);
