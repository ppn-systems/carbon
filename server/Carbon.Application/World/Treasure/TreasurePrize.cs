// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Treasure;

/// <summary>A won hunt: its row is deleted with the payment that the delete releases. Call under the world lock.</summary>
internal sealed class TreasurePrize(TreasureHuntLedger ledger, BagLocks bags, PlayerDeeds deeds, HuntFlush flush)
{
    /// <summary><see langword="false"/> while the player's saves are held: nothing is paid then (ADR-085 D5).</summary>
    public bool TryWinLocked(PlayerState state, TreasureHunt hunt)
    {
        if (bags.IsBagLocked(state.Session.ConnectionId))
        {
            return false;
        }

        TreasurePayment payment = new(
            hunt.Record.CharacterId, state.Session.PlayerNetworkId, hunt.Record.Tier, hunt.Record.TileX, hunt.Record.TileY);
        ledger.DeleteLocked(payment.CharacterId, payment);
        deeds.RecordDeed(state, AchievementDeed.TreasureFound, hunt.Record.Tier);
        flush.Start();
        return true;
    }
}
