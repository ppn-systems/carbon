// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Economy.LuckyWheel;

/// <summary>What <see cref="LuckyWheelPayment.Pay"/> answers: the refusal, or the wedges and the money they won.</summary>
/// <param name="Refusal">Why nothing was drawn, or <see cref="LuckyWheelRefusal.None"/>.</param>
/// <param name="Wedges">The wedge of each roll, in order; empty when refused.</param>
/// <param name="Gold">Gold won by all rolls together.</param>
/// <param name="Diamonds">Diamonds won by all rolls together.</param>
public readonly record struct LuckyWheelOutcome(LuckyWheelRefusal Refusal, ReadOnlyMemory<byte> Wedges, long Gold, long Diamonds)
{
    /// <summary>Returns the outcome of a spin that draws nothing.</summary>
    public static LuckyWheelOutcome Refused(LuckyWheelRefusal refusal) => new(refusal, ReadOnlyMemory<byte>.Empty, 0L, 0L);
}
