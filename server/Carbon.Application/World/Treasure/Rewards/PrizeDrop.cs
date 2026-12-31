// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Economy.Treasure;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Treasure.Rewards;

/// <summary>Rolls and drops a won treasure once the delete of its hunt is stored, so that it pays once (ADR-088).</summary>
internal sealed class PrizeDrop(
    TreasureHuntLedger ledger,
    WorldTables tables,
    TreasureRolls rolls,
    PlayerRegistry players,
    TreasureLoot loot,
    HuntingGround ground,
    TreasureStatuses statuses)
{
    /// <summary>Runs once per tick under the world lock.</summary>
    public void StepLocked()
    {
        if (tables.Treasure is not { } table)
        {
            return;
        }

        while (ledger.PayableCount > 0 && ledger.TryDequeuePayableLocked(out TreasurePayment? payment))
        {
            this.DropLocked(table, payment!);
        }
    }

    private void DropLocked(TreasureTable table, TreasurePayment payment)
    {
        DeterministicRandom random = rolls.NextLocked(rolls.Key, payment.NetworkId);
        Span<TreasureDrop> drops = stackalloc TreasureDrop[TreasureTable.MaxDrops];
        int count = table.Roll(table.MapOfTier(payment.Tier), ref random, drops, out long gold);
        PlayerState? state = players.FindByCharacter(payment.CharacterId);
        loot.DropPrizeLocked(
            ground.CentreOf(payment.TileX, payment.TileY), drops[..count], gold, payment.CharacterId,
            state?.Session.PlayerNetworkId ?? payment.NetworkId);
        if (state is not null)
        {
            statuses.QueueLocked(state.Session.ConnectionId, TreasureEvent.Found);
        }
    }
}
