// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication.Visibility;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Admin.Navigation;

/// <summary>Carries a player to another place at an operator's word. Call under the world lock.</summary>
internal sealed class AdminTeleport(
    float tileSize,
    WorldSimulation simulation,
    ChunkWorld2D chunkWorld,
    WorldPopulation population,
    ICharacterChanges characters,
    DuelService duels)
{
    /// <summary>Calls off the duel of a player about to be moved.</summary>
    public void ReleaseLocked(PlayerState target) => duels.CancelLocked(target);

    public void MoveLocked(PlayerState target, Vector2 destWorldPos)
    {
        if (simulation.Entities.HasTransform(target.Entity))
        {
            simulation.Entities.GetTransform(target.Entity).Position = destWorldPos;
        }

        simulation.EnqueueCommand(SimulationCommand.Teleport(target.Entity, destWorldPos));
        if (simulation.Entities.HasVelocity(target.Entity))
        {
            simulation.Entities.SetVelocity(target.Entity, new Velocity2D(0f, 0f, 5f));
        }

        (target.LastStreamedChunkX, target.LastStreamedChunkY) = TileSpace.ChunkOf(destWorldPos, tileSize);
        chunkWorld.UpdateAroundPosition(destWorldPos, chunkRadius: WorldDefaults.StreamChunkRadius, evictionRadius: 8, stream: target.Session.ConnectionId);
        population.PopulateAround(destWorldPos);
        characters.MarkDirty(target, inventoryChanged: false);
    }
}
