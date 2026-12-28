// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Random;

namespace Carbon.Economy.WorldBoss;

/// <summary>The pure rules of a world boss turn (ADR-102): when, who, how strong and who earned it.</summary>
public static class WorldBossRules
{
    /// <summary>Gets the first turn that appears after <paramref name="unixSeconds"/>; turn n appears at n periods.</summary>
    public static long NextTurn(long unixSeconds, int periodSeconds) => Math.DivRem(unixSeconds, periodSeconds).Quotient + 1;

    /// <summary>
    /// Picks the species of a turn from the secret key alone, never the one of the turn before. Even turns are free; an odd
    /// turn avoids both even neighbours. So nothing has to be stored, and a restart changes nothing.
    /// </summary>
    public static int PickSpecies(GameplayKey key, long turn, int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 3);
        if ((turn & 1L) == 0L)
        {
            return Even(key, turn, count);
        }

        int before = Even(key, turn - 1L, count);
        int after = Even(key, turn + 1L, count);
        int low = Math.Min(before, after);
        int high = Math.Max(before, after);
        DeterministicRandom random = key.CreateRandom(GameplayDomain.WorldBoss, (ulong)turn, 1UL);
        int pick = random.NextInt(0, count - (low == high ? 1 : 2));
        pick += pick >= low ? 1 : 0;
        pick += low != high && pick >= high ? 1 : 0;
        return pick;
    }

    /// <summary>Gets the boss level: the median stage of the players present, inside the table's range.</summary>
    /// <param name="stages">Stages of the players present; sorted in place.</param>
    /// <param name="minLevel">Lowest level.</param>
    /// <param name="maxLevel">Highest level.</param>
    public static int Level(Span<int> stages, int minLevel, int maxLevel)
    {
        if (stages.IsEmpty)
        {
            return minLevel;
        }

        stages.Sort();
        int middle = stages.Length / 2;
        int median = (stages.Length & 1) == 1 ? stages[middle] : (stages[middle - 1] + stages[middle]) / 2;
        return Math.Clamp(median, minLevel, maxLevel);
    }

    /// <summary>
    /// Gets the species of a scheduled turn that follows <paramref name="previous"/>: the pick itself, or the next in the list
    /// when a called boss has just been that one.
    /// </summary>
    public static int AfterPrevious(int pick, int previous, int count) => pick == previous ? (pick + 1) % count : pick;

    /// <summary>
    /// Picks the species of a boss called by a horn from the secret key, never <paramref name="previous"/> (-1 for none).
    /// </summary>
    public static int PickCalled(GameplayKey key, long appearUnix, int previous, int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 3);
        bool avoids = previous >= 0 && previous < count;
        DeterministicRandom random = key.CreateRandom(GameplayDomain.WorldBoss, (ulong)appearUnix, 0UL);
        int pick = random.NextInt(0, avoids ? count - 1 : count);
        return avoids && pick >= previous ? pick + 1 : pick;
    }

    /// <summary>Gets whether the scheduled turn after <paramref name="unixSeconds"/> is too close for a horn.</summary>
    public static bool IsScheduledSoon(WorldBossDocument settings, long unixSeconds)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return SecondsToNextTurn(settings, unixSeconds) <= settings.CallHoldBackSeconds;
    }

    /// <summary>Gets the seconds left until the next scheduled boss appears.</summary>
    public static long SecondsToNextTurn(WorldBossDocument settings, long unixSeconds)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return (NextTurn(unixSeconds, settings.PeriodSeconds) * settings.PeriodSeconds) - unixSeconds;
    }

    /// <summary>
    /// Gets the maximum health with <paramref name="participants"/> players in the fight;
    /// <paramref name="isAlone"/> is a singleplayer world.
    /// </summary>
    public static float MaxHealth(WorldBossDocument settings, float lairHealth, int participants, bool isAlone)
    {
        ArgumentNullException.ThrowIfNull(settings);
        int extra = Math.Clamp(participants, 1, settings.MaxScaledPlayers) - 1;
        float factor = isAlone ? settings.AloneHealthMultiplier : settings.HealthMultiplier;
        return lairHealth * factor * (1f + (settings.HealthPerExtraPlayer * extra));
    }

    /// <summary>Gets whether a contribution earns a reward: enough damage, or enough blows and enough time near.</summary>
    public static bool Qualifies(WorldBossDocument settings, float damage, float maxHealth, int hits, int nearSeconds)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return (damage > 0f && damage >= maxHealth * settings.QualifyDamageFraction) ||
            (hits >= settings.QualifyHits && nearSeconds >= settings.QualifyNearSeconds);
    }

    /// <summary>
    /// Whether a tile <paramref name="dx"/>, <paramref name="dy"/> from the spot lies where nothing may be built (ADR-102 D7).
    /// </summary>
    public static bool IsInClearance(WorldBossDocument settings, long dx, long dy)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return (dx * dx) + (dy * dy) < (long)settings.StructureClearanceTiles * settings.StructureClearanceTiles;
    }

    private static int Even(GameplayKey key, long turn, int count) =>
        key.CreateRandom(GameplayDomain.WorldBoss, (ulong)turn, 0UL).NextInt(0, count);
}
