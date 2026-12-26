// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;

namespace Carbon.Application.World.Fishing;

/// <summary>What a player asks of fishing: the requests queued for the tick, and their run on it.</summary>
internal sealed class FishingRequests(FishingCast cast, FishingReel reel, WorldCommandQueue commands) : IWorldFishingService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.FishingCast, WorldCommandKind.FishingReel];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFishingCastAsync(ulong connectionId, int tileX, int tileY) =>
        commands.SubmitAsync(WorldCommandKind.FishingCast, connectionId, tileX: tileX, tileY: tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFishingReelAsync(ulong connectionId) =>
        commands.SubmitAsync(WorldCommandKind.FishingReel, connectionId, tileX: 0, tileY: 0);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => new(
        command.Kind == WorldCommandKind.FishingCast
            ? cast.TryFishingCast(command.ConnectionId, command.TileX, command.TileY)
            : reel.TryFishingReel(command.ConnectionId),
        0);
}
