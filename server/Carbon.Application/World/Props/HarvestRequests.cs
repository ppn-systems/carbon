// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Building;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Props;

/// <summary>The harvest key as a request: queued for the tick (ADR-017) and run under the world lock.</summary>
internal sealed class HarvestRequests(Lock gate, bool isForbidden, HarvestSwing swing, WorldCommandQueue commands)
    : IWorldHarvestService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.HarvestProp];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitHarvestPropAsync(ulong connectionId, int tileX, int tileY) =>
        commands.SubmitAsync(WorldCommandKind.HarvestProp, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command)
    {
        if (isForbidden)
        {
            return new WorldMutationOutcome(OpStatus.Forbidden, 0);
        }

        lock (gate)
        {
            return swing.Swing(command.ConnectionId, command.TileX, command.TileY);
        }
    }
}
