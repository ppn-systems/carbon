// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Tower;

/// <summary>One resolved item stack of a milestone reward.</summary>
/// <param name="ItemId">Item id.</param>
/// <param name="Count">Stack size.</param>
public readonly record struct TowerReward(uint ItemId, int Count);
