// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;

namespace Carbon.Economy.Gems.Drilling;

/// <summary>What one attempt at drilling did.</summary>
/// <param name="Status">Whether it ran.</param>
/// <param name="Opened">Whether it opened the socket.</param>
/// <param name="GoldSpent">Gold charged; the attempt also took one bit.</param>
public readonly record struct DrillAttempt(OpStatus Status, bool Opened = false, long GoldSpent = 0L);
