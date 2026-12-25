// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Characters;

namespace Carbon.Application.World.Combat;

/// <summary>
/// What a monster's attack is, read when the attack is made, so that it lands the same when the monster is gone by then:
/// the word for the death message, the level, the kind of damage and the effects it can leave.
/// </summary>
/// <param name="ArchetypeId">Species of the attacker.</param>
/// <param name="Level">Level of the attacker, for mitigation and the level of its procs.</param>
/// <param name="ProcLevelBonus">Levels its rank adds to a proc.</param>
/// <param name="AffixMask">Champion affixes of the attacker.</param>
/// <param name="Kind">Kind of damage.</param>
/// <param name="Attack">The attack's own effect, or else a champion affix's.</param>
/// <param name="Rare">The effect of a rare monster of its species.</param>
internal readonly record struct MonsterBlow(
    ushort ArchetypeId,
    int Level,
    int ProcLevelBonus,
    byte AffixMask,
    DamageKind Kind,
    MonsterBlowProc Attack,
    MonsterBlowProc Rare);

/// <summary>A status effect a blow may leave: none when <paramref name="EffectKey"/> is <see langword="null"/>.</summary>
internal readonly record struct MonsterBlowProc(string? EffectKey, float Chance, byte Level);
