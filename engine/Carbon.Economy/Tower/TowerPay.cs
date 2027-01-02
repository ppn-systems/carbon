// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Tower;

/// <summary>What one floor paid when it was passed for the first time.</summary>
/// <param name="Gold">Gold.</param>
/// <param name="Items">Item stacks, each item once.</param>
public sealed record TowerPay(long Gold, IReadOnlyList<TowerReward> Items);
