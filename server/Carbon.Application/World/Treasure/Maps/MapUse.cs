// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Economy.Treasure;
using Carbon.Maps.Data;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Treasure.Maps;

/// <summary>A player uses a treasure map (ADR-088 D4). Call under the world lock.</summary>
internal sealed class MapUse(
    HuntingGround ground,
    WorldTables tables,
    WorldSimulation simulation,
    BagLocks bags,
    RunningHunts hunts,
    MapStudy study,
    TreasureStatuses statuses)
{
    /// <summary>Whether the item is a treasure map and this world is not the one hunts run in.</summary>
    public bool IsOutOfPlace(uint itemId) =>
        !ground.HostsHunts && tables.Treasure is { } table && table.TryGetMap(itemId, out _);

    /// <summary>Whether the item was a map, whatever came of using it.</summary>
    public bool TryUseLocked(PlayerState state, uint itemId)
    {
        if (tables.Treasure is not { } table || !table.TryGetMap(itemId, out TreasureMap map))
        {
            return false;
        }

        ulong connectionId = state.Session.ConnectionId;
        if (hunts.Find(state.SourceCharacter.Id) is { } running)
        {
            // One hunt at a time.
            statuses.QueueLocked(connectionId, running.Standing, running);
            return true;
        }

        Guid id = state.SourceCharacter.Id;
        if (ground.HostsHunts && !study.IsStudyingLocked(id) && !hunts.IsUnsettledLocked(id) && !bags.IsBagLocked(connectionId) &&
            simulation.Entities.HasTransform(state.Entity))
        {
            study.BeginLocked(table, state, map, TileSpace.TileOf(simulation.Entities.GetTransform(state.Entity).Position, ground.TileSize));
        }

        return true;
    }
}
