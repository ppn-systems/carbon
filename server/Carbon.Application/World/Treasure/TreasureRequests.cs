// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;
using System.Threading;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Treasure;

/// <summary>The two requests of a hunter: dig, give up.</summary>
internal sealed class TreasureRequests(
    Lock gate,
    PlayerRegistry players,
    WorldSimulation simulation,
    WorldTables tables,
    RunningHunts hunts,
    TreasureDig dig)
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

            if (tables.Economy?.Treasure is not { } table ||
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
}
