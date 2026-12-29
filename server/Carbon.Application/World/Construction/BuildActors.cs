// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Construction;

/// <summary>Who builds: a player's owner id, tile and best tool. Call under the world lock.</summary>
internal sealed class BuildActors(WorldSimulation simulation, WorldTables tables, float tileSize, bool isForbidden)
{
    /// <summary>
    /// Builds the actor of a player: its owner id (from <paramref name="characterId"/>), its tile and the best tool tier it
    /// carries. Fails when the player entity is gone.
    /// </summary>
    public bool TryCreate(Entity entity, Guid characterId, ReadOnlySpan<ItemSlot> inventory, out BuildActor actor, bool isCreative = false)
    {
        if (!simulation.Entities.IsAlive(entity) || !simulation.Entities.HasTransform(entity))
        {
            actor = default;
            return false;
        }

        Vector2 pos = simulation.Entities.GetTransform(entity).Position;
        actor = new BuildActor(
            StructureOwners.OwnerIdOf(characterId),
            TileSpace.TileOf(pos.X, tileSize),
            TileSpace.TileOf(pos.Y, tileSize),
            isCreative ? byte.MaxValue : tables.ItemRules.GetBestBuildToolTier(inventory),
            isCreative);
        return true;
    }

    /// <summary>
    /// The actor of a building order. Every order needs one, so a world without building refuses them all here
    /// (ADR-136 D7). A blow is no order and asks <see cref="TryCreate"/>.
    /// </summary>
    public bool TryCreateForOrder(PlayerState state, out BuildActor actor)
    {
        actor = default;
        return !isForbidden && this.TryCreate(state.Entity, state.SourceCharacter.Id, state.Inventory.Slots, out actor, state.IsCreative);
    }
}
