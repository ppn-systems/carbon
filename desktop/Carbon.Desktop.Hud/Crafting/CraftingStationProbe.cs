// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Economy.Vendor;
using Carbon.Items.Crafting;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>Whether a recipe's station is in reach, by <see cref="CraftingVenueRule"/>, the rule the server applies.</summary>
internal sealed class CraftingStationProbe
{
    private readonly Func<Vector2, float, NpcCapabilities, bool> _hasNearbyNpc;
    private readonly IWorldTerrainView _terrain;
    private readonly INpcCapabilityLookup _npcs;

    public CraftingStationProbe(IWorldTerrainView terrain, INpcCapabilityLookup npcs)
    {
        _terrain = terrain;
        _npcs = npcs;
        _hasNearbyNpc = this.HasNearbyNpc;
    }

    /// <summary>Returns whether <paramref name="station"/> serves the local player where they stand.</summary>
    public bool IsInReach(CraftingStation station)
    {
        if (station == CraftingStation.None)
        {
            return true;
        }

        if (!_terrain.IsReady || _terrain.ChunkWorld is not { } chunks)
        {
            return false;
        }

        return CraftingVenueRule.IsAvailable(station, chunks.Hand, _terrain.LocalPlayerInterpolatedPosition, _hasNearbyNpc);
    }

    private bool HasNearbyNpc(Vector2 position, float radius, NpcCapabilities capability)
    {
        IReadOnlyList<RemoteEntityView> entities = _terrain.RemoteEntities;
        for (int i = 0; i < entities.Count; i++)
        {
            RemoteEntityView entity = entities[i];
            if (entity.Kind == EntityKind.Npc &&
                (_npcs.GetNpcCapabilities(entity.ArchetypeId) & capability) != 0 &&
                _terrain.ChunkWorld.Hand.ReachesPoint(position, entity.Position, radius))
            {
                return true;
            }
        }

        return false;
    }
}
