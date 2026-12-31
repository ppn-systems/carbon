// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Pets;
using Carbon.Creatures.Pets;
using Carbon.Primitives.Time;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets.Combat;

/// <summary>A following pet's turn of the fight: whom to go for, the way there, and the blows. Call under the world lock.</summary>
internal sealed class PetFight
{
    private readonly WorldSimulation _simulation;
    private readonly PetPursuit _pursuit;
    private readonly PetMovement _movement;
    private readonly PetWounds _wounds;
    private readonly PetBite _bite;
    private readonly IWorldClock _clock;
    private readonly ushort _tickRate;

    public PetFight(
        WorldSimulation simulation,
        PetPursuit pursuit,
        PetMovement movement,
        PetWounds wounds,
        PetBite bite,
        IWorldClock clock,
        ushort tickRate)
    {
        _simulation = simulation;
        _pursuit = pursuit;
        _movement = movement;
        _wounds = wounds;
        _bite = bite;
        _clock = clock;
        _tickRate = tickRate;
    }

    /// <summary>Moves the pet and settles what it deals and takes; a starving one goes for nothing.</summary>
    /// <returns>Whether it goes for a monster.</returns>
    public bool StepLocked(PlayerState owner, PetRules rules, PetRecord pet)
    {
        PetCompanion companion = owner.Companion;
        Vector2 ownerPosition = _simulation.Entities.GetTransform(owner.Entity).Position;
        Entity target = pet.IsStarving ? Entity.Null : _pursuit.Choose(companion.Aim, rules, ownerPosition);
        companion.Aim.Engage(target, _clock.CurrentTick + SimulationTicks.CutOff(rules.Settings.BiteSeconds, _tickRate));
        float distance = _movement.MoveLocked(companion, owner.Entity, target, _clock.CurrentTick);
        if (!target.IsValid)
        {
            return false;
        }

        if (distance <= PetHabits.BiteReachPixels && !_wounds.SufferLocked(owner, rules, pet, target))
        {
            _bite.BiteLocked(owner, rules, pet, target, ownerPosition);
        }

        return true;
    }
}
