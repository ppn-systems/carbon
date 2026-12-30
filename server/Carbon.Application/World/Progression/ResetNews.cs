// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Progression.Skills;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Progression;

/// <summary>What is seen of a reset: the body, the flash around it and the new numbers. Call under the world lock.</summary>
internal sealed class ResetNews(WorldSimulation simulation, PlayerUpdateReplicator updates, CombatAnnouncer announcer)
{
    public void Show(PlayerState state)
    {
        if (simulation.Entities.HasTransform(state.Entity))
        {
            Vector2 pos = simulation.Entities.GetTransform(state.Entity).Position;
            updates.StageEquipment(state, pos);
            announcer.QueueSkillCast(pos, Vector2.UnitX, state.Session.PlayerNetworkId, (byte)SkillCatalog.VitalSurgeId);
        }

        updates.StageStats(state, leveledUp: false);
    }
}
