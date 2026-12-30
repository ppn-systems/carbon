// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Building;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Sleep;

/// <summary>Takes the requests to sleep until dawn and runs them on the tick (ADR-200 D6).</summary>
internal sealed class SleepRequests(Lock gate, PlayerRegistry players, Sleepers sleepers, WorldCommandQueue commands)
    : IWorldSleepService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.SleepUntilDawn];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSleepUntilDawnAsync(ulong connectionId) =>
        commands.SubmitAsync(WorldCommandKind.SleepUntilDawn, connectionId, 0);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command)
    {
        lock (gate)
        {
            return new(
                players.TryGetByConnection(command.ConnectionId, out PlayerState? state) ? sleepers.TryDozeLocked(state) : OpStatus.Forbidden,
                0);
        }
    }
}
