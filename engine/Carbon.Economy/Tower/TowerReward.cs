// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Tower;

/// <summary>One item stack a passed floor pays.</summary>
/// <param name="ItemId">Item id.</param>
/// <param name="Count">Stack size.</param>
public readonly record struct TowerReward(uint ItemId, int Count);
