// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Application.World.Commands;

namespace Carbon.Application.World.Fishing;

/// <summary>What a player asks of fishing: the requests queued for the tick, and their run on it.</summary>
internal sealed class FishingRequests(FishingCast cast, FishingReel reel, FishingPlay play, WorldCommandQueue commands) : IWorldFishingService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.FishingCast, WorldCommandKind.FishingReel, WorldCommandKind.FishingPlay];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFishingCastAsync(ulong connectionId, int tileX, int tileY) =>
        commands.SubmitAsync(WorldCommandKind.FishingCast, connectionId, tileX: tileX, tileY: tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFishingReelAsync(ulong connectionId) =>
        commands.SubmitAsync(WorldCommandKind.FishingReel, connectionId, tileX: 0, tileY: 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFishFightAsync(ulong connectionId, ushort firstStep, byte count, ulong held) =>
        commands.SubmitTargetedAsync(WorldCommandKind.FishingPlay, connectionId, held, firstStep, count, 0);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command)
    {
        if (command.Kind == WorldCommandKind.FishingCast)
        {
            return new(cast.TryFishingCast(command.ConnectionId, command.TileX, command.TileY), 0);
        }

        if (command.Kind == WorldCommandKind.FishingReel)
        {
            return new(reel.TryFishingReel(command.ConnectionId), 0);
        }

        ulong held = (uint)command.TileX | ((ulong)(uint)command.TileY << 32);
        return new(play.TryPlayFishFight(command.ConnectionId, command.Arg0, command.Arg1, held), 0);
    }
}
