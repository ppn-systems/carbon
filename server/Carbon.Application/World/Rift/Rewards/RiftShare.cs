// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy.Currency;

namespace Carbon.Application.World.Rift.Rewards;

/// <summary>A member's gold of a won run: into the purse, or owed until there is one with room (ADR-106 D6, ADR-120).</summary>
internal sealed class RiftShare(
    RiftPayouts payouts, RiftLedger ledger, RewardDelivery delivery, ICharacterChanges characters, WorldChatService notices)
{
    /// <summary>Keeps the gold of a member who is not here.</summary>
    public void Owe(Guid characterId, long gold) => payouts.Owe(characterId, gold, ledger);

    /// <summary>Pays a member who is here. Call under the world lock.</summary>
    /// <returns>The gold that went into the purse now.</returns>
    public long Pay(ulong connectionId, Guid characterId, PlayerState state, RiftClear clear, long gold)
    {
        if (!clear.Paid)
        {
            notices.QueueSystemNoticeLocked(connectionId, SystemNoticeKind.RiftRewardSpent, []);
            return 0L;
        }

        // ADR-120: with no room the gold waits, like that of an absent member.
        if (!delivery.TryPay(state, gold, 0L, CurrencyReason.Rift))
        {
            payouts.Owe(characterId, gold, ledger);
            return 0L;
        }

        characters.MarkDirty(state, inventoryChanged: true);
        return gold;
    }
}
