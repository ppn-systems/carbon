// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Creatures.Pets;
using Carbon.Primitives.Time;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets.Combat;

/// <summary>What a pet is told of its owner's fight: what the owner struck and who struck back. Call under the world lock.</summary>
internal sealed class PetAttention
{
    private readonly WorldSimulation _simulation;
    private readonly IWorldClock _clock;
    private readonly ushort _tickRate;

    public PetAttention(WorldSimulation simulation, IWorldClock clock, ushort tickRate)
    {
        _simulation = simulation;
        _clock = clock;
        _tickRate = tickRate;
    }

    /// <summary>The owner struck this monster; the pet's own bite does not renew it.</summary>
    public void NoteBlowLocked(PlayerState owner, ulong monsterNetworkId)
    {
        if (!owner.Companion.Aim.IsBiting && _simulation.TryGetEntityByNetworkId(monsterNetworkId, out Entity monster))
        {
            owner.Companion.Aim.NoteStruck(monster, this.RememberedUntil());
        }
    }

    /// <summary>A monster struck at the owner.</summary>
    public void NoteAttackerLocked(PlayerState owner, Entity attacker) => owner.Companion.Aim.NoteAttacker(attacker, this.RememberedUntil());

    private ulong RememberedUntil() => _clock.CurrentTick + SimulationTicks.Whole(PetHabits.TargetMemorySeconds, _tickRate);
}
