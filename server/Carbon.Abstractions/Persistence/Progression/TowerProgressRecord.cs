// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Abstractions.Persistence.Progression;

/// <summary>A character's challenge tower progress (<c>tower_progress</c>, ADR-225 D8).</summary>
/// <param name="HighestFloor">Highest floor ever passed; every floor up to it has paid.</param>
/// <param name="WaitingGold">Gold that waits at the keeper.</param>
/// <param name="WaitingItems">Items that wait at the keeper, each item once.</param>
public readonly record struct TowerProgressRecord(int HighestFloor, long WaitingGold, IReadOnlyList<TowerHolding>? WaitingItems)
{
    /// <summary>Gets whether anything waits.</summary>
    public bool HasWaiting => this.WaitingGold > 0L || this.WaitingItems is { Count: > 0 };
}
