// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;
using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Economy.Treasure;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Treasure;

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
        !ground.HostsHunts && tables.Economy?.Treasure is { } table && table.TryGetMap(itemId, out _);

    /// <summary>Whether the item was a map, whatever came of using it.</summary>
    public bool TryUseLocked(PlayerState state, uint itemId)
    {
        if (tables.Economy?.Treasure is not { } table || !table.TryGetMap(itemId, out TreasureMap map))
        {
            return false;
        }

        ulong connectionId = state.Session.ConnectionId;
        if (hunts.Find(state.SourceCharacter.Id) is { } running)
        {
            // One hunt at a time.
            statuses.QueueLocked(connectionId, TreasureEvent.Circle, running);
            return true;
        }

        Guid id = state.SourceCharacter.Id;
        if (ground.HostsHunts && !study.IsStudyingLocked(id) && !hunts.IsUnsettledLocked(id) && !bags.IsBagLocked(connectionId) &&
            simulation.Entities.HasTransform(state.Entity))
        {
            study.BeginLocked(table, state, map, ground.TileAt(simulation.Entities.GetTransform(state.Entity).Position));
        }

        return true;
    }
}
