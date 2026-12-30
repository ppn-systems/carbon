// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.WorldChat;
using Carbon.Economy.Currency;

namespace Carbon.Application.World.Rift.Rewards;

/// <summary>
/// Gold of cleared rifts that could not be paid when the boss fell: the member was disconnected (ADR-106 D6) or the wallet
/// had no room (ADR-120). The day's reward is taken then; the gold waits here, shared by the worlds of a server, until the
/// character is in one of them with room for it, and until the day's count that was taken is stored. It lives only as long as the server runs.
/// </summary>
internal sealed class RiftPayouts
{
    private readonly ConcurrentDictionary<Guid, Debt> _owed = new();

    // A further reward is news again: the player is told the new sum.
    public void Owe(Guid characterId, long gold, RiftLedger ledger) =>
        _owed.AddOrUpdate(
            characterId, new Debt(gold, ledger, Told: false), (_, before) => new Debt(before.Gold + gold, ledger, Told: false));

    /// <summary>Pays the members of this world who are owed. Call under the world lock.</summary>
    public void PayLocked(
        PlayerRegistry players, BagLocks bags, ICharacterChanges changes, WorldChatService notices, RewardDelivery delivery)
    {
        if (_owed.IsEmpty)
        {
            return;
        }

        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            Guid id = state.SourceCharacter.Id;
            if (!_owed.TryGetValue(id, out Debt debt) || bags.IsBagLocked(pair.Key) || debt.Ledger.IsUnsaved(id))
            {
                continue;
            }

            if (!WalletRoom.Fits(state, debt.Gold, 0L))
            {
                if (!debt.Told && _owed.TryUpdate(id, debt with { Told = true }, debt))
                {
                    WalletRoom.Tell(notices, state, debt.Gold, 0L);
                }

                continue;
            }

            if (!_owed.TryRemove(new KeyValuePair<Guid, Debt>(id, debt)))
            {
                continue;
            }

            // The purse was asked above, so this pays.
            _ = delivery.TryPay(state, debt.Gold, 0L, CurrencyReason.Rift);
            changes.MarkDirty(state, inventoryChanged: true);
        }
    }

    private readonly record struct Debt(long Gold, RiftLedger Ledger, bool Told);
}
