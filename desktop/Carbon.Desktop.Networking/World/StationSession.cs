// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Repair;
using Carbon.Progression.Actors;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Networking.World;

/// <summary>Whether the player stands close enough to a smith, anvil or workbench to use it, judged as the server does.</summary>
internal sealed class StationSession
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly SyncedItemCatalog _items;
    private readonly SyncedNpcCatalog _npcs;

    /// <summary>Initializes the session.</summary>
    public StationSession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        SyncedItemCatalog items,
        SyncedNpcCatalog npcs)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _npcs = npcs ?? throw new ArgumentNullException(nameof(npcs));
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool IsNearForgeStation(float maxDistance = InteractionReach.TalkPx)
    {
        if (!_avatar.IsReady || _world.ChunkWorld is null)
        {
            return false;
        }

        Vector2 playerPos = _avatar.Position;
        HandRule hand = _world.ChunkWorld.Hand;
        lock (_world.Gate)
        {
            foreach (RemoteEntityState s in _world.Entities)
            {
                if (s.Kind == EntityKind.Npc &&
                    (_npcs.Current.GetSpec(s.ArchetypeId).Capabilities & NpcCapabilities.ForgeArtisan) != 0 &&
                    hand.ReachesPoint(playerPos, s.Motion.Position, maxDistance))
                {
                    return true;
                }
            }

            return IsAnvilInReach(hand, playerPos);
        }
    }

    /// <summary>Returns whether an intact forge anvil stands within the server's crafting reach (<see cref="InteractionReach.Station"/>).</summary>
    public static bool IsAnvilInReach(HandRule hand, Vector2 playerPos) =>
        hand.TryFindPiece(playerPos, StructureKind.ForgeAnvil, StructureKind.ForgeAnvil, InteractionReach.Station, out _, out _);

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public int GetRepairStationTier(RepairVenue venue)
    {
        RepairTable table = _items.Rules.Repair;
        if (!_avatar.IsReady || _world.ChunkWorld is null || venue == RepairVenue.None)
        {
            return 0;
        }

        Vector2 playerPos = _avatar.Position;
        lock (_world.Gate)
        {
            if (venue == RepairVenue.Blacksmith)
            {
                foreach (RemoteEntityState s in _world.Entities)
                {
                    if (s.Kind == EntityKind.Npc &&
                        (_npcs.Current.GetSpec(s.ArchetypeId).Capabilities & NpcCapabilities.ForgeArtisan) != 0 &&
                        _world.ChunkWorld.Hand.ReachesPoint(playerPos, s.Motion.Position, table.Stations.BlacksmithReach))
                    {
                        return table.Stations.Blacksmith;
                    }
                }

                return 0;
            }

            // The order the server asks in: the anvil is the better station, the workbench serves where none is reached.
            ThingReach reach = new(table.Stations.StationReachTiles, ReachMeasure.TileSquare);
            HandRule hand = _world.ChunkWorld.Hand;
            if (hand.TryFindPiece(playerPos, StructureKind.ForgeAnvil, StructureKind.ForgeAnvil, reach, out _, out _))
            {
                return table.Stations.ForgeAnvil;
            }

            return hand.TryFindPiece(playerPos, StructureKind.Workbench, StructureKind.Workbench, reach, out _, out _)
                ? table.Stations.Workbench
                : 0;
        }
    }
}
