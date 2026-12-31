// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Economy.Trading;

/// <summary>A cart as the buyer confirmed it: its lines, and the prices they were shown at.</summary>
/// <param name="lines">Cart lines (stock slot, item, units).</param>
/// <param name="epoch">The epoch the buyer's view was priced in.</param>
/// <param name="gold">The total the buyer confirmed.</param>
public readonly ref struct ConfirmedCart(ReadOnlySpan<TradeLine> lines, long epoch, long gold)
{
    /// <summary>Gets the cart lines.</summary>
    public ReadOnlySpan<TradeLine> Lines { get; } = lines;

    /// <summary>Gets the epoch the buyer's view was priced in.</summary>
    public long Epoch { get; } = epoch;

    /// <summary>Gets the total the buyer confirmed.</summary>
    public long Gold { get; } = gold;
}
