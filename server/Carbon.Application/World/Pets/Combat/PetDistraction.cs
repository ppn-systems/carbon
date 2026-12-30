// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.AI.Threat;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players.Pets;
using Carbon.Application.World.WorldBoss;
using Carbon.Creatures.Pets;
using Carbon.Primitives.Time;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets.Combat;

/// <summary>
/// A pet draws the monster it fights away for a moment (ADR-104 D4); then the monster goes back to the owner: a pet is never
/// a shield. Call under the world lock.
/// </summary>
internal sealed class PetDistraction
{
    private readonly WorldSimulation _simulation;
    private readonly LivingMonsters _monsters;
    private readonly WorldBossFight _boss;
    private readonly IWorldClock _clock;
    private readonly ushort _tickRate;

    public PetDistraction(WorldSimulation simulation, LivingMonsters monsters, WorldBossFight boss, IWorldClock clock, ushort tickRate)
    {
        _simulation = simulation;
        _monsters = monsters;
        _boss = boss;
        _clock = clock;
        _tickRate = tickRate;
    }

    /// <summary>Distracts the monster the pet goes for, when the pet is ready and it is no event boss.</summary>
    public void TryStartLocked(PetCompanion companion)
    {
        Entity monster = companion.Aim.Engaged;
        ulong now = _clock.CurrentTick;
        if (!monster.IsValid || !companion.Hold.IsReady(now) || !_monsters.Includes(monster) || _boss.IsEventBoss(monster))
        {
            return;
        }

        ulong until = now + SimulationTicks.Whole(PetHabits.DistractionSeconds, _tickRate);
        companion.Hold.Take(monster, until, now + SimulationTicks.Whole(PetHabits.DistractionCooldownSeconds, _tickRate));
        _simulation.Entities.GetAttachmentStore<ThreatTable>()
            .GetOrAdd(monster, static () => new ThreatTable())
            .Taunt(companion.Body.Entity, until);
    }

    /// <summary>Lets go once the moment is over.</summary>
    public void ExpireLocked(PetCompanion companion, Entity owner)
    {
        if (companion.Hold.IsOver(_clock.CurrentTick))
        {
            this.EndLocked(companion, owner);
        }
    }

    /// <summary>Lets go now; the monster turns back to <paramref name="owner"/>.</summary>
    public void EndLocked(PetCompanion companion, Entity owner)
    {
        Entity monster = companion.Hold.Release();
        if (monster.IsValid && _simulation.Entities.IsAlive(monster))
        {
            EnemyLoss.TurnAway(_simulation.Entities, monster, companion.Body.Entity, owner);
        }
    }
}
