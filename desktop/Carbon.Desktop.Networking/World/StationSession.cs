// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Entities;
using Carbon.Desktop.Networking.Player;
using Carbon.Economy.Vendor;
using Carbon.Items.Crafting;
using Carbon.Items.Repair;
using Carbon.Maps.Building;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Networking.World;

/// <summary>Whether the player stands close enough to a smith, anvil or workbench to use it, judged as the server does.</summary>
internal sealed class StationSession
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly SyncedItemCatalog _items;
    private readonly SyncedNpcCatalog _npcs;
    private readonly Func<Vector2, float, NpcCapabilities, bool> _hasNearbyNpc;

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
        _hasNearbyNpc = this.HasNearbyNpc;
    }

    /// <inheritdoc cref="Abstractions.World.Ports.IGameplayController"/>
    public bool IsNearForgeStation(float maxDistance = InteractionReach.TalkPx)
    {
        if (!_avatar.IsReady || _world.ChunkWorld is null)
        {
            return false;
        }

        lock (_world.Gate)
        {
            return CraftingVenueRule.IsAvailable(
                CraftingStation.Forge, _world.ChunkWorld.Hand, _avatar.Position, _hasNearbyNpc, maxDistance);
        }
    }

    /// <inheritdoc cref="Abstractions.World.Ports.IGameplayController"/>
    public int GetRepairStationTier(RepairVenue venue)
    {
        RepairTable table = _items.Rules.Repair;
        if (!_avatar.IsReady || _world.ChunkWorld is null || venue == RepairVenue.None)
        {
            return 0;
        }

        lock (_world.Gate)
        {
            return RepairVenueRule.TierOf(venue, table.Stations, _world.ChunkWorld.Hand, _avatar.Position, _hasNearbyNpc);
        }
    }

    // Asked by both rules above, under the world gate.
    private bool HasNearbyNpc(Vector2 position, float radius, NpcCapabilities capability)
    {
        foreach (RemoteEntityState s in _world.Entities)
        {
            if (s.Kind == EntityKind.Npc &&
                (_npcs.Current.GetSpec(s.ArchetypeId).Capabilities & capability) != 0 &&
                _world.ChunkWorld!.Hand.ReachesPoint(position, s.Motion.Position, radius))
            {
                return true;
            }
        }

        return false;
    }
}
