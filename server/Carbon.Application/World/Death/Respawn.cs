// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Steps;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Death;
using Carbon.Economy.Currency;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Death;

/// <summary>
/// Stands a dead player up at their request: at the sanctuary for free, or where they fell for diamonds. Call under the
/// world lock.
/// </summary>
internal sealed class Respawn(
    bool isRiftWorld,
    WorldSimulation simulation,
    RevivalPrice price,
    IWorldClock clock,
    BagReplicator replicator,
    PlayerRevival revival,
    PlayerProtection protection)
{
    /// <returns>
    /// <see cref="OpStatus.Ok"/>, also for a player who already stands (nothing moves and nothing is taken), or
    /// <see cref="OpStatus.Forbidden"/> in a rift or when short on diamonds.
    /// </returns>
    public OpStatus StandUpLocked(PlayerState state, RespawnMode mode)
    {
        // Whoever raised them meanwhile (a heal, a change of world) left a death screen that must be able to end.
        if (!state.IsDead)
        {
            return OpStatus.Ok;
        }

        if (state.IsSpectator || // ADR-202 D10: nothing raises one whose life ended, a diamond included.
            isRiftWorld || // ADR-106 D3: the run raises its fallen, never a request.
            !simulation.Entities.IsAlive(state.Entity))
        {
            return OpStatus.Forbidden;
        }

        if (mode == RespawnMode.InPlaceWithDiamond)
        {
            long diamondCost = price.Diamonds;
            if (diamondCost > 0L)
            {
                if (!state.Wallet.TrySpend(CurrencyKind.Diamond, diamondCost, CurrencyReason.InPlaceRevive, clock.CurrentTick).IsOk)
                {
                    return OpStatus.Forbidden;
                }

                replicator.StageWallet(state);
            }
        }

        revival.Revive(state, teleportToSanctuary: mode == RespawnMode.Sanctuary);

        // ADR-124 D1: whoever stands up where they fell is left alone for a moment.
        if (mode == RespawnMode.InPlaceWithDiamond)
        {
            protection.GrantLocked(state);
        }

        return OpStatus.Ok;
    }
}
