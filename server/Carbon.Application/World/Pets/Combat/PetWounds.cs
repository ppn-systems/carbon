// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Pets.Care;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Pets;
using Carbon.Application.World.WorldBoss;
using Carbon.Contracts.Entities.Pets;
using Carbon.Creatures.Components;
using Carbon.Creatures.Pets;
using Carbon.Primitives.Time;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets.Combat;

/// <summary>What the monster a pet fights does to it, up to knocking it out (ADR-104 D5). Call under the world lock.</summary>
internal sealed class PetWounds
{
    private readonly WorldSimulation _simulation;
    private readonly WorldBossFight _boss;
    private readonly PetVitals _vitals;
    private readonly PetSpawner _spawner;
    private readonly TimeProvider _time;
    private readonly IWorldClock _clock;
    private readonly ushort _tickRate;

    public PetWounds(
        WorldSimulation simulation,
        WorldBossFight boss,
        PetVitals vitals,
        PetSpawner spawner,
        TimeProvider time,
        IWorldClock clock,
        ushort tickRate)
    {
        _simulation = simulation;
        _boss = boss;
        _vitals = vitals;
        _spawner = spawner;
        _time = time;
        _clock = clock;
        _tickRate = tickRate;
    }

    /// <summary>Lets the monster hurt the pet when its time has come; the event boss leaves pets alone.</summary>
    /// <returns>Whether the pet was knocked out and left the world.</returns>
    public bool SufferLocked(PlayerState owner, PetRules rules, PetRecord pet, Entity monster)
    {
        PetCompanion companion = owner.Companion;
        ulong now = _clock.CurrentTick;
        if (!companion.Aim.CanBeHurt(now) || _boss.IsEventBoss(monster) ||
            !_simulation.Entities.TryGetComponent(monster, out MonsterComponent stats))
        {
            return false;
        }

        companion.Aim.Hurt(now + SimulationTicks.CutOff(rules.Settings.BiteSeconds, _tickRate));
        pet.TakeHit(stats.Damage, rules);
        _vitals.ShowHealthLocked(owner, rules, pet);
        if (!pet.TryKnockOut(_time.GetUtcNow().ToUnixTimeMilliseconds(), rules))
        {
            return false;
        }

        companion.News.Tell(PetResult.KnockedOut);
        companion.News.Become(PetPresence.KnockedOut);
        _spawner.DespawnLocked(companion);
        return true;
    }
}
