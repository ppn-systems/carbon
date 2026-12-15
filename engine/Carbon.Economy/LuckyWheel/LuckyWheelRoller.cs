// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.LuckyWheel;
using Carbon.Primitives.Random;

namespace Carbon.Economy.LuckyWheel;

/// <summary>
/// Server-authoritative keyed prize roller for the Lucky Wheel (ADR-026, ADR-082).
/// Combines the public wedge layout (<see cref="LuckyWheelTable"/>) with server-only drop weights
/// (<see cref="LuckyWheelOddsTable"/>) and never uses <c>WorldSeed</c> or client-supplied randomness.
/// </summary>
public static class LuckyWheelRoller
{
    /// <summary>
    /// Derives the deterministic roll stream for one Lucky Wheel spin request from the server's secret epoch key,
    /// the current tick, the player's network id, and a monotonic spin counter.
    /// </summary>
    public static DeterministicRandom CreateRandom(in GameplayKey key, ulong tick, ulong ownerId, ulong spinNonce) =>
        key.CreateRandom(GameplayDomain.LuckyWheel, tick, ownerId, spinNonce);

    /// <summary>
    /// Rolls one prize wedge from <paramref name="wheel"/> weighted by server-only <paramref name="odds"/> on
    /// <paramref name="random"/> without allocating.
    /// </summary>
    public static LuckyWheelWedge Roll(LuckyWheelTable wheel, LuckyWheelOddsTable odds, ref DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(wheel);
        ArgumentNullException.ThrowIfNull(odds);
        if (!wheel.IsConfigured || !odds.IsConfigured || wheel.Wedges.Length != odds.WedgeCount)
        {
            throw new InvalidOperationException("LuckyWheelTable or LuckyWheelOddsTable is not configured.");
        }

        int pick = random.NextInt(0, odds.TotalWeight);
        return odds.PickByRoll(wheel, pick);
    }
}
