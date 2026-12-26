// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Common;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Application.World.FastTravel;

/// <summary>Renaming the waystone a player stands at (ADR-126), queued for the tick.</summary>
internal sealed class WaystoneRequests(Lock gate, FastTravelService travel, WorldCommandQueue commands) : IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.WaystoneRename];

    /// <summary>Queues the new name.</summary>
    public ValueTask<WorldMutationOutcome> SubmitRenameAsync(ulong connectionId, int tileX, int tileY, string name) =>
        commands.SubmitTargetedAsync(WorldCommandKind.WaystoneRename, connectionId, (uint)tileX | ((ulong)(uint)tileY << 32), name);

    /// <summary>Renames on the spot; takes the world lock.</summary>
    public OpStatus TryRename(ulong connectionId, int tileX, int tileY, string name)
    {
        lock (gate)
        {
            return travel.RenameLocked(connectionId, tileX, tileY, name);
        }
    }

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => command.Payload is string name
        ? new(this.TryRename(command.ConnectionId, command.TileX, command.TileY, name), 0)
        : new(OpStatus.Invalid, 0);
}
