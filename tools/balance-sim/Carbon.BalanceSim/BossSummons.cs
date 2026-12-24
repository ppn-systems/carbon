// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Creatures.Definitions;

namespace Carbon.BalanceSim;

/// <summary>The minions a boss calls during an arena fight, which the room cannot be cleared without killing.</summary>
internal static class BossSummons
{
    /// <summary>The server calls no more while this many monsters stand around the caller, so no more are left to kill.</summary>
    public const int MostStanding = 6;

    private const double TickRate = 30d;

    /// <summary>Minions of each species a fight of <paramref name="bossSeconds"/> leaves to kill.</summary>
    public static IReadOnlyList<(string MonsterId, int Count)> Called(MonsterDefinition boss, double bossSeconds)
    {
        List<(string, int)> called = [];
        int left = MostStanding;
        foreach (AttackProfileDefinition attack in boss.Attacks)
        {
            if (string.IsNullOrEmpty(attack.SummonMonsterId) || attack.SummonCount == 0 || left == 0)
            {
                continue;
            }

            // The share of the fight the boss's health lies in the attack's window.
            double share = (attack.MaxHpFraction > 0f ? attack.MaxHpFraction : 1f) - attack.MinHpFraction;
            double casts = Math.Ceiling(bossSeconds * share / Math.Max(1d, attack.CooldownTicks / TickRate));
            int count = (int)Math.Min(left, casts * attack.SummonCount);
            if (count > 0)
            {
                called.Add((attack.SummonMonsterId, count));
                left -= count;
            }
        }

        return called;
    }
}
