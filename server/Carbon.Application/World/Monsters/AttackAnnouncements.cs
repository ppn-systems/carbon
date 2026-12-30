// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Combat;
using Carbon.Application.World.Replication.Visibility;
using Carbon.Combat.Attacks;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Monsters;

/// <summary>The attack phases of the tick, told to the players who can see them. Call under the world lock.</summary>
internal sealed class AttackAnnouncements(WorldSimulation simulation, AreaOfInterest area, OutboundTickBuffer outbound)
{
    private readonly List<ulong> _viewers = new(64);

    /// <summary>Stages this tick's attack phases for the players who can see them.</summary>
    public void QueueAttackPhases()
    {
        ReadOnlySpan<AttackPhaseChangedEvent> phases = simulation.Events.Read<AttackPhaseChangedEvent>();
        for (int i = 0; i < phases.Length; i++)
        {
            AttackPhaseChangedEvent evt = phases[i];
            if (!simulation.TryGetNetworkIdentity(evt.Attacker, out NetworkIdentity identity) ||
                !simulation.Entities.HasTransform(evt.Attacker))
            {
                continue;
            }

            area.CollectViewers(simulation.Entities.GetTransform(evt.Attacker).Position, _viewers);
            if (_viewers.Count == 0)
            {
                continue;
            }

            (int offset, int count) = outbound.Pending.AddRecipients(CollectionsMarshal.AsSpan(_viewers));
            outbound.Pending.AttackPhases.Add(new OutboundAttackPhase(
                offset,
                count,
                new AttackPhaseSnapshot(
                    identity.NetworkId,
                    evt.Kind,
                    evt.Phase,
                    evt.Shape,
                    evt.TargetPosition.X,
                    evt.TargetPosition.Y,
                    evt.Direction.X,
                    evt.Direction.Y,
                    evt.AreaRadius,
                    evt.HalfAngleRadians,
                    (ushort)Math.Min(evt.PhaseDurationTicks, ushort.MaxValue),
                    evt.Progress,
                    evt.VisualVfxId)));
        }

        simulation.Events.Clear<AttackPhaseChangedEvent>();
    }
}
