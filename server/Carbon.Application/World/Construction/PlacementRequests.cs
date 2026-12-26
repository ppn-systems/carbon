// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players;
using Carbon.Application.World.Props;
using Carbon.Contracts.Common;
using Carbon.Items.Definitions;
using Carbon.Items.Harvesting;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Construction;

/// <summary>The three ways a player places pieces: one order, a drag of many and a kit from the hand.</summary>
internal sealed class PlacementRequests(
    Lock gate,
    BuilderLookup builders,
    BuildTools tools,
    Placing placing,
    SaplingPlanting saplings,
    BuildPauses pauses,
    ChunkWorld2D chunkWorld)
{
    private const int MaxDrag = 32;

    /// <summary>Synchronous form used by the tick and tests; handlers submit a command (ADR-017).</summary>
    public WorldMutationOutcome TryPlace(
        ulong connectionId,
        int tileX,
        int tileY,
        StructureKind type,
        StructureRotation rotation = StructureRotation.North,
        bool requireBuildTool = false)
    {
        if (type == StructureKind.None)
        {
            return new WorldMutationOutcome(OpStatus.Invalid, 0);
        }

        lock (gate)
        {
            if (!builders.TryResolve(connectionId, out PlayerState? state, out BuildActor actor))
            {
                return new WorldMutationOutcome(OpStatus.Forbidden, 0);
            }

            // A kit in the hand is its own tool: the same placement by the primary action asks for no hammer and no sight.
            bool inHand = tools.IsKitInHand(state, type);
            if (requireBuildTool && !tools.MayPlace(state, type) && !tools.CanTakeUpByHand(actor, tileX, tileY, type))
            {
                return new WorldMutationOutcome(OpStatus.Forbidden, 0);
            }

            if (inHand ? !builders.Reach.IsWithinRange(state.Entity, tileX, tileY) : !builders.Reach.IsInSight(state.Entity, tileX, tileY))
            {
                return new WorldMutationOutcome(OpStatus.OutOfRange, 0);
            }

            BuildMutationOutcome result = placing.Place(state, actor, tileX, tileY, type, rotation, out _);
            return BuildReplies.ToOutcome(chunkWorld, in result, tileX, tileY);
        }
    }

    /// <summary>Places up to 32 blueprints of one type and rotation; accepted sites wait in the builder's queue (ADR-046).</summary>
    public WorldMutationOutcome TryPlaceBatch(
        ulong connectionId,
        (int X, int Y)[] tiles,
        StructureKind type,
        StructureRotation rotation = StructureRotation.North,
        bool requireBuildTool = false)
    {
        ArgumentNullException.ThrowIfNull(tiles);

        if (type == StructureKind.None || tiles.Length == 0 || tiles.Length > MaxDrag)
        {
            return new WorldMutationOutcome(OpStatus.Invalid, 0);
        }

        lock (gate)
        {
            if (!builders.TryResolve(connectionId, out PlayerState? state, out BuildActor actor))
            {
                return new WorldMutationOutcome(OpStatus.Forbidden, 0);
            }

            bool equipped = !requireBuildTool || tools.MayPlace(state, type);
            int placedCount = 0;
            uint lastRevision = 0;
            BuildMutationOutcome firstFailure = default;
            BuildMutationOutcome noRoom = default;
            for (int i = 0; i < tiles.Length; i++)
            {
                (int x, int y) = tiles[i];
                BuildMutationOutcome result;
                bool heldBack = false;
                if (!equipped && !tools.CanTakeUpByHand(actor, x, y, type))
                {
                    result = BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
                }
                else if (!builders.Reach.IsInSight(state.Entity, x, y))
                {
                    result = BuildMutationOutcome.Fail(BuildOutcomeCode.OutOfReach);
                }
                else
                {
                    result = placing.Place(state, actor, x, y, type, rotation, out heldBack, batchPosition: placedCount);
                }

                if (heldBack && noRoom.Code == BuildOutcomeCode.Ok)
                {
                    noRoom = result;
                }

                if (result.IsSuccess)
                {
                    placedCount++;
                    lastRevision = BuildReplies.RevisionAt(chunkWorld, x, y);
                }
                else if (placedCount == 0 && firstFailure.Code == BuildOutcomeCode.Ok)
                {
                    firstFailure = result;
                }
            }

            if (placedCount == 0)
            {
                return BuildReplies.ToOutcome(firstFailure.Code == BuildOutcomeCode.Ok ? BuildMutationOutcome.Fail(BuildOutcomeCode.InvalidArgument) : firstFailure, 0);
            }

            // What did not fit is said, though the rest of the drag was taken and the order stands.
            if (noRoom.Code != BuildOutcomeCode.Ok)
            {
                pauses.Refuse(state.Session.ConnectionId, noRoom.Code);
            }

            return new WorldMutationOutcome(OpStatus.Ok, lastRevision);
        }
    }

    /// <summary>
    /// A placeable kit in the active hotbar slot selects a blueprint: the primary action places it on the aimed tile.
    /// The kit is not consumed; the blueprint's materials are (see <c>docs/building.md</c>).
    /// Returns whether anything was put down. Call on the tick, under the world lock.
    /// </summary>
    public bool PlaceFromHand(PlayerState state, ItemArchetype archetype)
    {
        if (!builders.TryCreateActor(state, out BuildActor actor))
        {
            return false;
        }

        StructureKind type = (StructureKind)archetype.PlaceableStructureType;
        (int x, int y) = builders.Reach.TileAt(state.PendingAttackAim);
        if (string.Equals(archetype.Code, PropYield.SaplingCode, StringComparison.Ordinal))
        {
            return saplings.PlantSapling(state, x, y) == OpStatus.Ok;
        }

        if (type == StructureKind.None || !builders.Reach.IsWithinRange(state.Entity, x, y))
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
