// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Progression.Config;

namespace Carbon.Progression.Rewards;

/// <summary>
/// How a party splits a kill's base SM/TN (ADR-101 D4). <c>n</c> members share <c>base × (1 + 0.1 × (n − 1))</c>
/// equally; each then applies their own level difference. Shares are counted in units of 1/600 point, so the split is
/// exact for one to five members and the sum never exceeds the pool times the bonus.
/// </summary>
public static class PartyRewardSplit
{
    /// <summary>The most members a party has (ADR-101 D1).</summary>
    public const int MaxMembers = 5;

    /// <summary>A monster counts as at most this many levels above a member's equivalent stage.</summary>
    public const int MaxLevelsAbove = 10;

    /// <summary>Units in one reward point; divisible by 10 × n for every party size.</summary>
    public const ulong UnitsPerPoint = 600UL;

    /// <summary>One member's share of <paramref name="basePoints"/>, in units.</summary>
    /// <param name="basePoints">Unscaled reward taken from the monster's pool.</param>
    /// <param name="members">Members sharing, 1 to <see cref="MaxMembers"/>.</param>
    public static ulong ShareUnits(ulong basePoints, int members)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(members, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(members, MaxMembers);

        // base × (10 + n − 1) / (10 × n) points = base × (9 + n) × (60 / n) units.
        return basePoints * (ulong)(9 + members) * (ulong)(60 / members);
    }

    /// <summary>
    /// The whole points a member is paid for a share, after their own level difference. The fraction left over stays
    /// in <paramref name="carry"/> for the next share, so small hits are not lost and nothing is rounded up.
    /// </summary>
    public static ulong Pay(ProgressionConfig config, ulong units, int monsterLevel, int memberStage, ref double carry)
    {
        ArgumentNullException.ThrowIfNull(config);
        int level = Math.Min(monsterLevel, memberStage + MaxLevelsAbove);
        double points = (units * (double)config.GetLevelDifferenceMultiplier(level, memberStage) / UnitsPerPoint) + carry;
        ulong paid = (ulong)Math.Floor(points + 1e-6);
        carry = Math.Max(0d, points - paid);
        return paid;
    }
}
