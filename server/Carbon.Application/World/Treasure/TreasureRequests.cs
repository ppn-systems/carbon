// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Treasure.Hunts;
using Carbon.Contracts.Common;
using Carbon.Economy.Treasure;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Treasure;

/// <summary>The two requests of a hunter: dig, give up. Queued for the tick, and run on it.</summary>
internal sealed class TreasureRequests(
    Lock gate,
    PlayerRegistry players,
    WorldSimulation simulation,
    WorldTables tables,
    RunningHunts hunts,
    TreasureDig dig,
    WorldCommandQueue commands) : IWorldTreasureService, IWorldCommandHandler
{
    /// <summary>
    /// Digs for the treasure. Synchronous form used by the tick and tests; handlers queue it for the tick. A refused
    /// request changes nothing.
    /// </summary>
    public OpStatus TryDig(ulong connectionId)
    {
        lock (gate)
        {
            if (!this.TryResolveLocked(connectionId, out PlayerState? state, out TreasureTable? table))
            {
                return OpStatus.Forbidden;
            }

            return hunts.Find(state.SourceCharacter.Id) is { } hunt ? dig.TryStartLocked(table, state, hunt) : OpStatus.NotFound;
        }
    }

    /// <summary>Gives the hunt up, on the tick as <see cref="TryDig"/>.</summary>
    public OpStatus TryGiveUp(ulong connectionId)
    {
        lock (gate)
        {
            if (!this.TryResolveLocked(connectionId, out PlayerState? state, out _))
            {
                return OpStatus.Forbidden;
            }

            if (hunts.Find(state.SourceCharacter.Id) is not { } hunt)
            {
                return OpStatus.NotFound;
            }

            hunts.GiveUpLocked(state, hunt);
            return OpStatus.Ok;
        }
    }

    private bool TryResolveLocked(ulong connectionId, [NotNullWhen(true)] out PlayerState? state, [NotNullWhen(true)] out TreasureTable? table)
    {
        state = null;
        table = tables.Treasure;
        return table is not null && players.TryGetByConnection(connectionId, out state) &&
            simulation.Entities.HasTransform(state.Entity) && simulation.Entities.HasHealth(state.Entity);
    }

    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.TreasureDig, WorldCommandKind.TreasureGiveUp];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDigAsync(ulong connectionId) => commands.SubmitAsync(WorldCommandKind.TreasureDig, connectionId, arg0: 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitGiveUpAsync(ulong connectionId) => commands.SubmitAsync(WorldCommandKind.TreasureGiveUp, connectionId, arg0: 0);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => new(
        command.Kind == WorldCommandKind.TreasureGiveUp ? this.TryGiveUp(command.ConnectionId) : this.TryDig(command.ConnectionId), 0);
}
