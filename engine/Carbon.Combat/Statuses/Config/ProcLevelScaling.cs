// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.Statuses.Config;

/// <summary>
/// How monster level and night raise a proc's level (ADR-036 D8):
/// <c>level + floor((monsterLevel - 1) / monsterLevelsPerEffectLevel) + (night ? nightBonusLevels : 0)</c>.
/// </summary>
public sealed class ProcLevelScaling
{
    /// <summary>Gets the monster levels per extra effect level; 0 turns monster level scaling off.</summary>
    public int MonsterLevelsPerEffectLevel { get; set; }

    /// <summary>Gets the extra effect levels for a hit that lands at night.</summary>
    public int NightBonusLevels { get; set; }
}
