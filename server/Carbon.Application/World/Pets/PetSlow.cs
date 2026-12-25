// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Application.World.WorldBoss;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Pets;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Pets;

/// <summary>The bite of a slowing pet slows a monster, but not the event boss (ADR-104 D4). Call under the world lock.</summary>
internal sealed class PetSlow
{
    private readonly StatusEffectService _statusEffects;
    private readonly LivingMonsters _monsters;
    private readonly WorldBossService _boss;

    public PetSlow(StatusEffectService statusEffects, LivingMonsters monsters, WorldBossService boss)
    {
        _statusEffects = statusEffects;
        _monsters = monsters;
        _boss = boss;
    }

    public void ApplyLocked(PlayerState owner, PetRules rules, PetRecord pet, Entity bitten)
    {
        if (rules.TryGetTrait(pet.Species, out PetTrait trait) && trait == PetTrait.Slow && _monsters.Includes(bitten) && !_boss.IsEventBoss(bitten) &&
            _statusEffects.Catalog.TryGetByKey("slowed", out StatusEffectDefinition slow))
        {
            _ = _statusEffects.Attach(bitten);
            _ = _statusEffects.Apply(bitten, slow, owner.Entity, StatusSource.Skill, 0);
        }
    }
}
