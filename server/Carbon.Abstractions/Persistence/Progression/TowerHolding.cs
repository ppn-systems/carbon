// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Persistence.Progression;

/// <summary>A stack of items that waits at the Tower Keeper.</summary>
/// <param name="ItemId">Item.</param>
/// <param name="Count">How many.</param>
public readonly record struct TowerHolding(uint ItemId, int Count);
