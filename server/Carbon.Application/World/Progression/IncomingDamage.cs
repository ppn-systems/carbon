// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Combat.Damage;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Creatures.Definitions;
using Carbon.Primitives.Random;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Progression;

/// <summary>
/// How a hit on a player resolves: the damage kind of a monster's blow, a deterministic dodge and mitigation. Called only
/// under the world lock.
/// </summary>
internal sealed class IncomingDamage
{
    private readonly WorldSimulation _simulation;
    private readonly DerivedStats _derived;
    private readonly IWorldClock _clock;
    private readonly IGameplayEntropy _entropy;
    private readonly HashSet<ushort> _casterArchetypes;

    /// <summary>Initializes a new instance of the <see cref="IncomingDamage"/> class.</summary>
    /// <param name="simulation">World simulation (player health components).</param>
    /// <param name="derived">The progression tuning in use.</param>
    /// <param name="monsters">Monster catalog (casters are monsters with a spell attack).</param>
    /// <param name="clock">The world clock.</param>
    /// <param name="entropy">Secret roll key source for evasion rolls (ADR-026).</param>
    public IncomingDamage(WorldSimulation simulation, DerivedStats derived, MonsterCatalog monsters, IWorldClock clock, IGameplayEntropy entropy)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _derived = derived ?? throw new ArgumentNullException(nameof(derived));
        ArgumentNullException.ThrowIfNull(monsters);
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _casterArchetypes = BuildCasterArchetypes(monsters);
    }

    /// <summary>The level a player, or a blow that names none, counts as attacking with: the stage of the power.</summary>
    public int LevelOfPower(ulong power) => _derived.Config.StagePower.GetEquivalentStage(power);

    /// <summary>
    /// Resolves a monster hit of <paramref name="rawDamage"/> on <paramref name="victim"/>: a deterministic dodge roll
    /// against the attacker's level, then <see cref="CombatDamage.TryResolve{TMitigation}"/> with the player's defense or
    /// magic resist (ADR-021 §4, audit DOM-1). An invulnerable victim avoids the hit like a dodge.
    /// </summary>
    /// <param name="victim">Player hit.</param>
    /// <param name="rawDamage">Damage before mitigation.</param>
    /// <param name="kind">Damage kind.</param>
    /// <param name="attackerLevel">Attacker level.</param>
    /// <param name="avoided">Whether the hit was dodged or refused (then the result is 0).</param>
    /// <returns>Damage to apply.</returns>
    public float Resolve(PlayerState victim, float rawDamage, DamageKind kind, int attackerLevel, out bool avoided)
    {
        ArgumentNullException.ThrowIfNull(victim);
        ProgressionConfig config = _derived.Config;
        DerivedCharacterStats stats = victim.Stats;
        ulong tick = _clock.CurrentTick;
        if (CombatRoll.Roll(
            config.Mitigation.GetEvasionChance(in stats, attackerLevel),
            _entropy.KeyAt(tick),
            CombatRoll.EvasionDomain,
            tick,
            victim.Session.PlayerNetworkId,
            ++victim.CombatRollNonce))
        {
            avoided = true;
            return 0f;
        }

        ProgressionDamageMitigation mitigation = new(config, stats, kind, attackerLevel);
        avoided = !CombatDamage.TryResolve(_simulation, victim.Entity, rawDamage, in mitigation, out float dealt);
        return avoided ? 0f : dealt;
    }

    /// <summary>The damage kind of a monster's blow (<see cref="MonsterDamageKind"/>).</summary>
    /// <param name="attackerArchetypeId">Attacking monster archetype.</param>
    /// <param name="kind">Attack kind.</param>
    /// <returns>The damage kind.</returns>
    public DamageKind KindOfMonsterBlow(ushort attackerArchetypeId, AttackKind kind) =>
        MonsterDamageKind.Of(_casterArchetypes.Contains(attackerArchetypeId), kind);

    private static HashSet<ushort> BuildCasterArchetypes(MonsterCatalog catalog)
    {
        HashSet<ushort> casters = [];
        foreach (MonsterDefinition def in catalog.Definitions)
        {
            if (def.Casts)
            {
                _ = casters.Add(def.ArchetypeId);
            }
        }

        return casters;
    }
}
