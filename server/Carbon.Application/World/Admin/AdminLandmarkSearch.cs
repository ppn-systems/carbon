// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.World.Admin;
using Carbon.Maps.Generators;

namespace Carbon.Application.World.Admin;

/// <summary>
/// An operator looks for a place. A search walks the generator, so <see cref="Search"/> holds the world lock only to
/// read where the actor stands.
/// </summary>
internal sealed class AdminLandmarkSearch(
    Lock gate,
    IWorldGenerator generator,
    AdminTargets targets,
    float tileSize) : IAdminAct
{
    public ReadOnlySpan<WorldAdminActionKind> Kinds => [WorldAdminActionKind.LocatePoi];

    public WorldAdminOutcome RunLocked(WorldAdminRequest request)
    {
        (int fromX, int fromY) = this.OriginTileLocked(request.ActorConnectionId);
        return WorldLandmarkLocator.LocateTarget(generator, request.StringArg0, fromX, fromY);
    }

    /// <summary>The same answer as <see cref="RunLocked"/>, for a caller that does not hold the world lock.</summary>
    public WorldAdminOutcome Search(WorldAdminRequest request)
    {
        int fromX;
        int fromY;
        lock (gate)
        {
            (fromX, fromY) = this.OriginTileLocked(request.ActorConnectionId);
        }

        return WorldLandmarkLocator.LocateTarget(generator, request.StringArg0, fromX, fromY);
    }

    private (int X, int Y) OriginTileLocked(ulong actorConnId)
    {
        Vector2 origin = targets.OriginLocked(actorConnId);
        return ((int)MathF.Floor(origin.X / tileSize), (int)MathF.Floor(origin.Y / tileSize));
    }
}
