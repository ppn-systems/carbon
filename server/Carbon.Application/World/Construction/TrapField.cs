// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

namespace Carbon.Application.World.Construction;

/// <summary>The spike traps of the world and what they do. Call under the world lock.</summary>
internal sealed class TrapField(BuildingGrid buildings, StructureCatalog catalog, float tileSize)
{
    /// <summary>Gets whether any trap still stands.</summary>
    public bool HasTraps => buildings.FiresAndTraps.HasActiveTraps;

    /// <summary>Gets the whole trap under a world position: its tile and its damage.</summary>
    public bool TryGetAt(Vector2 position, out int tileX, out int tileY, out float damage)
    {
        (tileX, tileY) = TileSpace.TileOf(position, tileSize);
        if (buildings.TryGetStructure(tileX, tileY, out StructureTile tile) &&
            tile.IsOccupied &&
            !tile.IsDestroyed &&
            tile.Type == StructureKind.SpikeTrap &&
            catalog.TryGet(tile.Type, out StructureDefinition definition) &&
            definition.TrapDamage > 0f)
        {
            damage = definition.TrapDamage;
            return true;
        }

        damage = 0f;
        return false;
    }
}
