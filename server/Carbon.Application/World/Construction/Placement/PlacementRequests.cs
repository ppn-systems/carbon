// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Construction.Placement;

/// <summary>A player asks to place pieces: one order or a drag of many.</summary>
internal sealed class PlacementRequests(
    Lock gate,
    BuilderLookup builders,
    TileReach reach,
    BuildTools tools,
    Placing placing,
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

            if (inHand ? !reach.IsWithinRange(state.Entity, tileX, tileY) : !reach.IsInSight(state.Entity, tileX, tileY))
            {
                return new WorldMutationOutcome(OpStatus.OutOfRange, 0);
            }

            BuildMutationOutcome result = placing.Place(state, actor, new PiecePlacement(tileX, tileY, type, rotation), out _);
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
                else if (!reach.IsInSight(state.Entity, x, y))
                {
                    result = BuildMutationOutcome.Fail(BuildOutcomeCode.OutOfReach);
                }
                else
                {
                    result = placing.Place(state, actor, new PiecePlacement(x, y, type, rotation), out heldBack, batchPosition: placedCount);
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
}
