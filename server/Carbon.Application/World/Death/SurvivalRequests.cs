// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Needs;
using Carbon.Contracts.Entities;
using System;
using System.Threading.Tasks;

namespace Carbon.Application.World.Death;

/// <summary>What a player asks of their own body in one world.</summary>
internal sealed class SurvivalRequests(SurvivalService survival, PlayerDeathService death, WorldCommandQueue commands) : IWorldSurvivalService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.SetResting, WorldCommandKind.Respawn];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSetRestingAsync(ulong connectionId, bool rest) =>
        commands.SubmitAsync(WorldCommandKind.SetResting, connectionId, rest ? (ushort)1 : (ushort)0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRespawnAsync(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary) =>
        commands.SubmitAsync(WorldCommandKind.Respawn, connectionId, (ushort)mode);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => new(
        command.Kind == WorldCommandKind.SetResting
            ? survival.TrySetResting(command.ConnectionId, command.Arg0 != 0)
            : death.TryRespawn(command.ConnectionId, (RespawnMode)command.Arg0),
        0);
}
