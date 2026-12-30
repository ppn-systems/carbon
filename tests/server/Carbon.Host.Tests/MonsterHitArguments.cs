// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.StatusEffects;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS;

namespace Carbon.Host.Tests;

/// <summary>A landed monster hit, spelled out as the tests of the effects it leaves choose it.</summary>
internal static class MonsterHitArguments
{
    public static bool OnMonsterHit(
        this MonsterHitStatuses statuses,
        Entity victim,
        ulong victimNetworkId,
        Entity attacker,
        ulong attackerNetworkId,
        ushort attackerArchetypeId,
        float dealt,
        float victimMaxHealth,
        ulong tick,
        int attackerLevel = 1,
        bool isNight = false,
        int extraProcLevel = 0,
        string? attackProcEffectKey = null,
        float attackProcChance = 1f,
        byte attackProcLevel = 1,
        StatusDurationWard ward = default,
        string? rareProcEffectKey = null,
        float rareProcChance = 0f,
        byte rareProcLevel = 1) =>
        statuses.OnMonsterHit(new LandedMonsterHit(
            victim,
            victimNetworkId,
            attacker,
            attackerNetworkId,
            dealt,
            victimMaxHealth,
            tick,
            isNight,
            ward,
            new MonsterBlow(
                attackerArchetypeId,
                attackerLevel,
                extraProcLevel,
                AffixMask: 0,
                DamageKind.Physical,
                new MonsterBlowProc(attackProcEffectKey, attackProcChance, attackProcLevel),
                new MonsterBlowProc(rareProcEffectKey, rareProcChance, rareProcLevel))));
}
