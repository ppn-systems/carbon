// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Treasure;
using Carbon.Contracts.Common;
using System.Threading;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Simulation.World;
using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;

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
    /// Digs or gives the hunt up. Synchronous form used by the tick and tests; handlers queue it for the tick. A refused
    /// request changes nothing.
    /// </summary>
    public OpStatus TryTreasureAction(ulong connectionId, TreasureAction action)
    {
        lock (gate)
        {
            if (action is not (TreasureAction.Dig or TreasureAction.GiveUp))
            {
                return OpStatus.Invalid;
            }

            if (tables.Treasure is not { } table ||
                !players.TryGetByConnection(connectionId, out PlayerState? state) ||
                !simulation.Entities.HasTransform(state.Entity) || !simulation.Entities.HasHealth(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            if (hunts.Find(state.SourceCharacter.Id) is not { } hunt)
            {
                return OpStatus.NotFound;
            }

            if (action == TreasureAction.GiveUp)
            {
                hunts.GiveUpLocked(state, hunt);
                return OpStatus.Ok;
            }

            return dig.TryStartLocked(table, state, hunt);
        }
    }


    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.TreasureDig];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTreasureActionAsync(ulong connectionId, TreasureAction action) =>
        commands.SubmitAsync(WorldCommandKind.TreasureDig, connectionId, arg0: (ushort)action);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => new(this.TryTreasureAction(command.ConnectionId, (TreasureAction)command.Arg0), 0);
}
