// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Actors.Poses;

/// <summary>
/// Whether somebody is on board (ADR-094): the item they hold is a boat and the water under them floats it, which the
/// client knows for itself and, from the synced held item, for everyone else.
/// </summary>
public static class BoatAboard
{
    /// <summary>Gets whether a character holding <paramref name="heldItem"/> at a position is on board.</summary>
    /// <param name="world">Terrain.</param>
    /// <param name="heldItem">Definition of the held item; <see langword="null"/> with empty hands.</param>
    /// <param name="position">Character position.</param>
    public static bool Is(ChunkWorld2D world, ItemArchetype? heldItem, Vector2 position)
    {
        ArgumentNullException.ThrowIfNull(world);
        return heldItem is { BoatSpeed: > 0f } && world.Physics.FloatsHull(position);
    }

    /// <summary>Gets whether the own character is on board: one who flies or has fallen is not.</summary>
    /// <param name="views">The hand and the terrain.</param>
    /// <param name="own">The hero's state.</param>
    public static bool IsLocal(in FigureViews views, in HeroViews own)
    {
        if (own.Combat.IsLocalPlayerFlying || WorldActorRenderer.IsLocalFallen(own))
        {
            return false;
        }

        uint held = views.Inventory.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount ? views.Inventory.GetInventorySlot(views.Inventory.SelectedHotbarSlot).ItemId : 0U;
        return Is(views.Terrain.ChunkWorld, ActorMotion.HeldDefinition(views.Inventory, held), views.Terrain.LocalPlayerInterpolatedPosition);
    }

    /// <summary>Gets whether another entity is on board: only a living player sails.</summary>
    /// <param name="terrain">The water.</param>
    /// <param name="inventory">The item definitions.</param>
    /// <param name="remote">The entity.</param>
    public static bool Is(IWorldTerrainView terrain, IWorldInventoryView inventory, in RemoteEntityView remote)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(inventory);
        if (remote.Kind != EntityKind.Player || (remote.MaxHealth > 0f && remote.CurrentHealth <= 0f) || remote.EquippedWeaponId == 0)
        {
            return false;
        }

        _ = inventory.Items.Rules.Items.TryGet(remote.EquippedWeaponId, out ItemArchetype? held);
        return Is(terrain.ChunkWorld, held, remote.Position);
    }

    /// <summary>Gets the art of the boat a held item calls, or <see langword="null"/>.</summary>
    /// <param name="art">Vector art.</param>
    /// <param name="heldItemId">The held item.</param>
    public static CompiledRideArt? ArtOf(IVectorArtLibrary? art, uint heldItemId) =>
        art is not null && heldItemId != 0U && art.TryGetRide(heldItemId, out CompiledRideArt? ride) && ride.Drive != RideDrive.Legs
            ? ride
            : null;
}
