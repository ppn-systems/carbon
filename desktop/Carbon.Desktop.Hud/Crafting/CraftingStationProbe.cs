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
    private IWorldReadModel? _world;

    public CraftingStationProbe() => _hasNearbyNpc = this.HasNearbyNpc;

    /// <summary>Returns whether <paramref name="station"/> serves the local player where they stand.</summary>
    public bool IsInReach(IWorldReadModel world, CraftingStation station)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (station == CraftingStation.None)
        {
            return true;
        }

        if (!world.IsReady || world.ChunkWorld is not { } chunks)
        {
            return false;
        }

        _world = world;
        return CraftingVenueRule.IsAvailable(station, chunks.Hand, world.LocalPlayerInterpolatedPosition, _hasNearbyNpc);
    }

    private bool HasNearbyNpc(Vector2 position, float radius, NpcCapabilities capability)
    {
        IReadOnlyList<RemoteEntityView> entities = _world!.RemoteEntities;
        for (int i = 0; i < entities.Count; i++)
        {
            RemoteEntityView entity = entities[i];
            if (entity.Kind == EntityKind.Npc &&
                (_world.GetNpcCapabilities(entity.ArchetypeId) & capability) != 0 &&
                _world.ChunkWorld!.Hand.ReachesPoint(position, entity.Position, radius))
            {
                return true;
            }
        }

        return false;
    }
}
