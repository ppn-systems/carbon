// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Economy.Series;

/// <summary>
/// How many attempts of a series gold and stock pay for (ADR-197): the scarcest of them decides. It says what a press can
/// make before it is sent; the series itself checks every attempt again as it runs.
/// </summary>
public readonly record struct AttemptFunds
{
    private AttemptFunds(long attempts) => this.Attempts = (int)Math.Min(attempts, int.MaxValue);

    /// <summary>Gets the attempts paid for.</summary>
    public int Attempts { get; }

    /// <summary>Gets what <paramref name="gold"/> pays for at <paramref name="price"/> an attempt; a free one is not limited by it.</summary>
    /// <param name="gold">Gold in the purse.</param>
    /// <param name="price">Gold of one attempt.</param>
    public static AttemptFunds OfGold(long gold, long price) => new(price > 0L ? Math.Max(0L, gold) / price : int.MaxValue);

    /// <summary>Returns these funds, also limited by a stock.</summary>
    /// <param name="held">How many are held.</param>
    /// <param name="perAttempt">How many one attempt takes.</param>
    public AttemptFunds LimitedBy(int held, int perAttempt) => new(Math.Min(this.Attempts, Math.Max(0, held) / perAttempt));
}
