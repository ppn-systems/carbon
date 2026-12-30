// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.Props;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Definitions;
using Carbon.Items.Harvesting;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Data;

namespace Carbon.Application.World.Construction;

/// <summary>A kit or a sapling put down from the hand, an act of the tick. Call under the world lock.</summary>
internal sealed class HandPlacement(BuildActors actors, TileReach reach, SaplingPlanting saplings, Placing placing, BuildPauses pauses)
{
    /// <summary>
    /// A placeable kit in the active hotbar slot selects a blueprint: the primary action places it on the aimed tile.
    /// The kit is not consumed; the blueprint's materials are (see <c>docs/world/building.md</c>).
    /// Returns whether anything was put down.
    /// </summary>
    public bool Place(PlayerState state, ItemArchetype archetype)
    {
        if (!actors.TryCreateForOrder(state, out BuildActor actor))
        {
            return false;
        }

        StructureKind type = (StructureKind)archetype.PlaceableStructureType;
        (int x, int y) = TileSpace.TileOf(state.PendingAttackAim, reach.TileSize);
        if (string.Equals(archetype.Code, PropYield.SaplingCode, StringComparison.Ordinal))
        {
            return saplings.PlantSapling(state, x, y) == OpStatus.Ok;
        }

        if (type == StructureKind.None || !reach.IsWithinRange(state.Entity, x, y))
        {
            return false;
        }

        BuildMutationOutcome placed = placing.Place(state, actor, x, y, type, StructureRotation.North, out bool heldBack);
        if (heldBack)
        {
            pauses.Refuse(state.Session.ConnectionId, placed.Code);
        }

        return placed.IsSuccess;
    }
}
