// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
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
    public bool IsNearForgeStation(float maxDistance = StationReach.NpcPx)
    {
        if (!_avatar.IsReady || _world.ChunkWorld is null)
        {
            return false;
        }

        Vector2 playerPos = _avatar.Position;
        float maxDistSq = maxDistance * maxDistance;
        lock (_world.Gate)
        {
            foreach (KeyValuePair<ulong, RemoteEntityState> kvp in _world.RemoteEntities)
            {
                RemoteEntityState s = kvp.Value;
                if (s.Kind == EntityKind.Npc &&
                    (_npcs.Current.GetSpec(s.ArchetypeId).Capabilities & NpcCapabilities.ForgeArtisan) != 0 &&
                    Vector2.DistanceSquared(playerPos, s.Position) <= maxDistSq)
                {
                    return true;
                }
            }

            return IsAnvilInReach(_world.ChunkWorld.Buildings, playerPos, _avatar.TileSize);
        }
    }

    /// <summary>Returns whether an intact forge anvil stands within the server's crafting reach (<see cref="StationReach"/>).</summary>
    public static bool IsAnvilInReach(IReadOnlyBuildingGrid buildings, Vector2 playerPos, float tileSize) =>
        StationReach.IsNearStructure(buildings, playerPos, tileSize, StructureKind.ForgeAnvil, StructureKind.ForgeAnvil, StationReach.StructureTiles);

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
                foreach (KeyValuePair<ulong, RemoteEntityState> kvp in _world.RemoteEntities)
                {
                    RemoteEntityState s = kvp.Value;
                    if (s.Kind == EntityKind.Npc &&
                        (_npcs.Current.GetSpec(s.ArchetypeId).Capabilities & NpcCapabilities.ForgeArtisan) != 0 &&
                        Vector2.DistanceSquared(playerPos, s.Position) <= table.BlacksmithReach * table.BlacksmithReach)
                    {
                        return table.BlacksmithTier;
                    }
                }

                return 0;
            }

            int ptx = (int)MathF.Floor(playerPos.X / _avatar.TileSize);
            int pty = (int)MathF.Floor(playerPos.Y / _avatar.TileSize);
            int best = 0;
            int reach = table.StationReachTiles;
            for (int dy = -reach; dy <= reach; dy++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    if (_world.ChunkWorld.Buildings.TryGetStructure(ptx + dx, pty + dy, out StructureTile st) && !st.IsDestroyed)
                    {
                        int tier = st.Type == StructureKind.ForgeAnvil ? table.ForgeAnvilTier
                            : st.Type == StructureKind.Workbench ? table.WorkbenchTier
                            : 0;
                        best = Math.Max(best, tier);
                    }
                }
            }

            return best;
        }
    }
}
