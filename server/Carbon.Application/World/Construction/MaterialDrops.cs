// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Construction;

namespace Carbon.Application.World.Construction;

/// <summary>Lays materials on the ground at the middle of a tile. Call under the world lock.</summary>
internal sealed class MaterialDrops(GroundLootService groundLoot, WorldTables tables, float tileSize) : IMaterialSink
{
    private Vector2 _position;

    /// <summary>Points the drops at a tile and returns them.</summary>
    public IMaterialSink At(int tileX, int tileY)
    {
        _position = new Vector2((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        return this;
    }

    /// <inheritdoc/>
    public void Add(string itemId, int quantity)
    {
        if (quantity > 0 && MaterialItems.TryResolve(tables, itemId, out uint id, out _))
        {
            ItemSlot stack = new(id, quantity);
            groundLoot.Spawn(_position, in stack);
        }
    }
}
