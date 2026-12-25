// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Creatures.Definitions;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.StatusEffects;

/// <summary>
/// What a landed monster hit causes (ADR-029 D7): the heavy-hit effect, the attack's and the rare monster's own effect,
/// and each proc of the monster type, rolled on the secret proc roll. Holds the table of procs per monster type. Called
/// only from inside the world lock.
/// </summary>
internal sealed class MonsterHitStatuses
{
    // Proc indexes of the two effects that are not in the type's list.
    private const int AttackProcIndex = -1;
    private const int RareProcIndex = -2;

    private readonly StatusEffectService _statusEffects;
    private readonly MonsterCatalog _monsters;
    private readonly IGameplayEntropy _entropy;
    private readonly Dictionary<ushort, MonsterProcEntry[]> _procsByArchetype = [];

    /// <summary>Initializes a new instance of the <see cref="MonsterHitStatuses"/> class.</summary>
    public MonsterHitStatuses(StatusEffectService statusEffects, MonsterCatalog monsters, IGameplayEntropy entropy)
    {
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _monsters = monsters ?? throw new ArgumentNullException(nameof(monsters));
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        this.RebuildProcTable();
    }

    /// <summary>Rebuilds the table of procs from the definitions in effect.</summary>
    public void RebuildProcTable()
    {
        _procsByArchetype.Clear();
        ReadOnlySpan<MonsterDefinition> monsters = _monsters.Definitions;
        IReadOnlyList<MonsterProcEntry> procs = _statusEffects.Catalog.MonsterProcs;
        List<MonsterProcEntry> matches = [];
        for (int m = 0; m < monsters.Length; m++)
        {
            matches.Clear();
            for (int p = 0; p < procs.Count; p++)
            {
                if (string.Equals(procs[p].Monster, monsters[m].Id, StringComparison.Ordinal))
                {
                    matches.Add(procs[p]);
                }
            }

            if (matches.Count > 0)
            {
                _procsByArchetype[monsters[m].ArchetypeId] = [.. matches];
            }
        }
    }

    /// <summary>
    /// Applies the effects of one hit: the heavy-hit effect when the mitigated damage reaches the configured share of max
    /// HP, then each proc whose roll succeeds. A proc with <c>minDamageFraction</c> rolls only on a hit that heavy. A
    /// proc's level grows with the attacker's level and at night (ADR-036 D8). The victim's <paramref name="ward"/>
    /// (ADR-052 ward lines) and <c>dungeon_ward</c> shorten some effects.
    /// </summary>
    /// <returns>Whether the victim's buffer changed.</returns>
    public bool OnMonsterHit(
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
        byte rareProcLevel = 1)
    {
        if (dealt <= 0f)
        {
            return false;
        }

        StatusEffectCatalog catalog = _statusEffects.Catalog;
        bool hasHeavy = catalog.HeavyHitEffect is not null && victimMaxHealth > 0f && dealt >= catalog.HeavyHitMinDamageFraction * victimMaxHealth;
        bool hasAttackProc = !string.IsNullOrEmpty(attackProcEffectKey) && attackProcChance > 0f;
        bool hasRareProc = !string.IsNullOrEmpty(rareProcEffectKey) && rareProcChance > 0f;
        bool hasArchetypeProcs = _procsByArchetype.TryGetValue(attackerArchetypeId, out MonsterProcEntry[]? procs) && procs.Length > 0;
        if (!hasHeavy && !hasAttackProc && !hasRareProc && !hasArchetypeProcs)
        {
            return false;
        }

        bool changed = false;
        if (hasHeavy && catalog.HeavyHitEffect is { } heavy)
        {
            changed |= _statusEffects.Apply(victim, heavy, attacker, StatusSource.HeavyHit, attackerArchetypeId);
        }

        if (!hasAttackProc && !hasRareProc && !hasArchetypeProcs)
        {
            return changed;
        }

        if (!ward.HasDungeonWard && _statusEffects.HasDungeonWard(victim))
        {
            ward = ward with { HasDungeonWard = true };
        }

        Hit hit = new(victim, attacker, attackerArchetypeId, victimNetworkId, attackerNetworkId, tick, _entropy.KeyAt(tick), ward);

        if (hasAttackProc &&
            catalog.TryGetByKey(attackProcEffectKey!, out StatusEffectDefinition attackProc) &&
            hit.Roll(AttackProcIndex) < attackProcChance)
        {
            changed |= this.ApplyProc(in hit, attackProc, 0f, Math.Max((byte)1, attackProcLevel) + extraProcLevel);
        }

        if (hasRareProc &&
            catalog.TryGetByKey(rareProcEffectKey!, out StatusEffectDefinition rareProc) &&
            hit.Roll(RareProcIndex) < rareProcChance)
        {
            changed |= this.ApplyProc(in hit, rareProc, 0f, Math.Max((byte)1, rareProcLevel) + extraProcLevel);
        }

        if (!hasArchetypeProcs)
        {
            return changed;
        }

        for (int i = 0; i < procs!.Length; i++)
        {
            MonsterProcEntry proc = procs[i];
            if (proc.MinDamageFraction > 0f && (victimMaxHealth <= 0f || dealt < proc.MinDamageFraction * victimMaxHealth))
            {
                continue;
            }

            if (hit.Roll(i) < proc.Chance)
            {
                int rawLevel = catalog.ProcLevels.LevelOf(proc, attackerLevel, isNight) + extraProcLevel;
                changed |= this.ApplyProc(in hit, proc.Effect, proc.DurationSeconds, rawLevel);
            }
        }

        return changed;
    }

    private bool ApplyProc(in Hit hit, StatusEffectDefinition effect, float durationSeconds, int level) =>
        _statusEffects.Apply(
            hit.Victim,
            effect,
            hit.Attacker,
            StatusSource.Monster,
            hit.ArchetypeId,
            hit.Ward.DurationOf(effect, durationSeconds),
            level: effect.ClampLevel((byte)Math.Clamp(level, 1, byte.MaxValue)));

    // What every proc of one hit shares.
    private readonly record struct Hit(
        Entity Victim,
        Entity Attacker,
        ushort ArchetypeId,
        ulong VictimNetworkId,
        ulong AttackerNetworkId,
        ulong Tick,
        GameplayKey Key,
        StatusDurationWard Ward)
    {
        public double Roll(int procIndex)
        {
            GameplayKey key = this.Key;
            return StatusProcRoll.Sample(in key, this.Tick, this.VictimNetworkId, this.AttackerNetworkId, procIndex);
        }
    }
}
