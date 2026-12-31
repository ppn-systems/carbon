// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Actors.Mounts;

/// <summary>
/// Who rides (ADR-105): a character is riding when the item they hold is a mount, the ground allows it and no hit has
/// thrown them, all of which the client knows for itself and, from the synced held item and visual effects, for everyone
/// else.
/// </summary>
internal static class MountRiding
{
    /// <summary>Gets the mount item a character rides, or 0 on foot.</summary>
    /// <param name="world">Terrain.</param>
    /// <param name="kind">World kind.</param>
    /// <param name="worldId">World identifier.</param>
    /// <param name="heldItem">Definition of the held item; <see langword="null"/> with empty hands.</param>
    /// <param name="effects">The character's visual effects; a thrown rider is on foot.</param>
    /// <param name="position">Character position.</param>
    public static uint Resolve(
        ChunkWorld2D world,
        WorldKind kind,
        string worldId,
        ItemArchetype? heldItem,
        ActorVisualEffectMask effects,
        Vector2 position)
    {
        ArgumentNullException.ThrowIfNull(world);
        return heldItem is { MountSpeed: > 0f } &&
            (effects & ActorVisualEffectMask.Unsaddled) == 0 &&
            MountRules.AllowsRiding(world, kind, worldId, position)
                ? heldItem.Id
                : 0U;
    }

    /// <summary>Gets the animal under a character, or <see langword="null"/> on foot or without art.</summary>
    /// <param name="art">Vector art.</param>
    /// <param name="terrain">The ground and the world it belongs to.</param>
    /// <param name="inventory">The item definitions.</param>
    /// <param name="heldItemId">The character's held item.</param>
    /// <param name="effects">The character's visual effects.</param>
    /// <param name="position">Character position.</param>
    public static CompiledRideArt? ArtUnder(IVectorArtLibrary? art, IWorldTerrainView terrain, IWorldInventoryView inventory, uint heldItemId, ActorVisualEffectMask effects, Vector2 position)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        if (art is null || ActorMotion.HeldDefinition(inventory, heldItemId) is not { MountSpeed: > 0f } held)
        {
            return null;
        }

        uint ridden = Resolve(terrain.ChunkWorld, terrain.WorldKind, terrain.WorldId, held, effects, position);
        return ridden != 0U && art.TryGetRide(ridden, out CompiledRideArt? mount) ? mount : null;
    }
}
