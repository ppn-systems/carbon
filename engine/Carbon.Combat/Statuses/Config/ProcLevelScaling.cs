// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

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

    /// <summary>
    /// Gets the level <paramref name="proc"/> applies: its base level, plus one per
    /// <see cref="MonsterLevelsPerEffectLevel"/> monster levels above 1 (monster level already grows with distance from the
    /// world origin), plus <see cref="NightBonusLevels"/> at night, clamped to the effect's <c>maxLevel</c>.
    /// </summary>
    /// <param name="proc">The proc.</param>
    /// <param name="monsterLevel">Attacker's level.</param>
    /// <param name="isNight">Whether the hit lands at night.</param>
    /// <returns>The level, 1..maxLevel.</returns>
    public byte LevelOf(MonsterProcEntry proc, int monsterLevel, bool isNight)
    {
        ArgumentNullException.ThrowIfNull(proc);
        int level = proc.Level;
        if (this.MonsterLevelsPerEffectLevel > 0)
        {
            level += Math.Max(0, monsterLevel - 1) / this.MonsterLevelsPerEffectLevel;
        }

        if (isNight)
        {
            level += this.NightBonusLevels;
        }

        return proc.Effect.ClampLevel((byte)Math.Clamp(level, 1, byte.MaxValue));
    }
}
