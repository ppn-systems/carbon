// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Combat.Statuses;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using System;

namespace Carbon.Application.World.StatusEffects;

/// <summary>
/// The one reader of the damage pulses of a tick (ADR-029): a pulse on a player and a pulse on a monster each go their way.
/// </summary>
internal sealed class StatusPulses(WorldSimulation simulation, PlayerRegistry players, PlayerPulses onPlayers, MonsterPulses onMonsters)
{
    public void ProcessStatusPulsesLocked()
    {
        ReadOnlySpan<StatusPulseEvent> pulses = simulation.Events.Read<StatusPulseEvent>();
        for (int i = 0; i < pulses.Length; i++)
        {
            StatusPulseEvent pulse = pulses[i];
            if (pulse.Applied <= 0f ||
                !simulation.Entities.HasTransform(pulse.Target) ||
                !simulation.Entities.HasHealth(pulse.Target))
            {
                continue;
            }

            if (players.TryGetByEntity(simulation, pulse.Target, out PlayerState? state))
            {
                onPlayers.PulseLocked(state, in pulse);
            }
            else if (simulation.TryGetNetworkIdentity(pulse.Target, out NetworkIdentity monsterNet))
            {
                onMonsters.PulseLocked(monsterNet.NetworkId, in pulse);
            }
        }

        simulation.Events.Clear<StatusPulseEvent>();
    }
}
