// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Shrines;

/// <summary>What a player asks of a shrine: a prayer, queued for the tick and started on it.</summary>
internal sealed class ShrineRequests(Lock gate, ShrineService shrines, WorldCommandQueue commands) : IWorldShrineService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.ShrinePray];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitShrinePrayAsync(ulong connectionId, int tileX, int tileY) =>
        commands.SubmitAsync(WorldCommandKind.ShrinePray, connectionId, tileX, tileY);

    /// <summary>Starts a prayer on the spot; takes the world lock.</summary>
    public OpStatus TryPray(ulong connectionId, int tileX, int tileY)
    {
        lock (gate)
        {
            return shrines.TryPrayLocked(connectionId, tileX, tileY);
        }
    }

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => new(this.TryPray(command.ConnectionId, command.TileX, command.TileY), 0);
}
