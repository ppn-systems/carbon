// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Treasure.Hunts;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Treasure.Rewards;

/// <summary>A won hunt: its row is deleted with the payment that the delete releases. Call under the world lock.</summary>
internal sealed class TreasurePrize(TreasureHuntLedger ledger, BagLocks bags, PlayerDeeds deeds, HuntFlush flush) : IHuntPayout, IClosesWithWorld
{
    private bool _closed;

    /// <inheritdoc/>
    public void FailPending()
    {
    }

    /// <summary>The world ticks no more: a won hunt keeps its row, since no tick is left to drop the treasure.</summary>
    public void CloseLocked() => _closed = true;

    /// <summary>
    /// <see langword="false"/> while the player's saves are held (ADR-085 D5) or once the prize is closed: nothing is paid
    /// then.
    /// </summary>
    public bool TryWinLocked(PlayerState state, TreasureHunt hunt)
    {
        if (_closed || bags.IsBagLocked(state.Session.ConnectionId))
        {
            return false;
        }

        TreasurePayment payment = new(
            hunt.Record.CharacterId, state.Session.PlayerNetworkId, hunt.Record.Tier, hunt.Record.TileX, hunt.Record.TileY);
        ledger.DeleteLocked(payment.CharacterId, payment);
        deeds.RecordDeed(state, AchievementDeed.TreasureFound, hunt.Record.Tier);
        deeds.RecordQuestDeed(state, PlayerDeed.Treasure, 0U);
        flush.Start();
        return true;
    }
}
