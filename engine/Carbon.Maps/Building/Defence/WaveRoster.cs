// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Building.Defence;

/// <summary>Who comes in a wave (ADR-096): the last monster of the last wave is the elite, the others are drawn.</summary>
public static class WaveRoster
{
    /// <summary>Gets whether the <paramref name="index"/>-th monster of the running wave is the elite.</summary>
    public static bool IsElite(RaidClock clock, int index)
    {
        ArgumentNullException.ThrowIfNull(clock);
        return clock.IsLastWave && index == clock.WaveSize - 1;
    }

    /// <summary>Gets the monster id; the elite costs no draw.</summary>
    public static string Pick(DefenceRules rules, bool isElite, ref DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return isElite ? rules.EliteMonster : rules.Monsters[random.NextInt(0, rules.Monsters.Count)];
    }
}
