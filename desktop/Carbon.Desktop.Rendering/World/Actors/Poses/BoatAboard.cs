// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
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
    /// <param name="world">The hero, the hand and the terrain.</param>
    public static bool IsLocal(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (world.IsLocalPlayerFlying || WorldActorRenderer.IsLocalFallen(world))
        {
            return false;
        }

        uint held = world.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount ? world.GetInventorySlot(world.SelectedHotbarSlot).ItemId : 0U;
        return Is(world.ChunkWorld, ActorMotion.HeldDefinition(world, held), world.LocalPlayerInterpolatedPosition);
    }

    /// <summary>Gets whether another entity is on board: only a living player sails.</summary>
    /// <param name="world">Terrain and item definitions.</param>
    /// <param name="remote">The entity.</param>
    public static bool Is(IWorldReadModel world, in RemoteEntityView remote)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (remote.Kind != EntityKind.Player || (remote.MaxHealth > 0f && remote.CurrentHealth <= 0f) || remote.EquippedWeaponId == 0)
        {
            return false;
        }

        _ = world.Items.Rules.Items.TryGet(remote.EquippedWeaponId, out ItemArchetype? held);
        return Is(world.ChunkWorld, held, remote.Position);
    }

    /// <summary>Gets the art of the boat a held item calls, or <see langword="null"/>.</summary>
    /// <param name="art">Vector art.</param>
    /// <param name="heldItemId">The held item.</param>
    public static CompiledRideArt? ArtOf(IVectorArtLibrary? art, uint heldItemId) =>
        art is not null && heldItemId != 0U && art.TryGetRide(heldItemId, out CompiledRideArt? ride) && ride.Drive != RideDrive.Legs
            ? ride
            : null;
}
