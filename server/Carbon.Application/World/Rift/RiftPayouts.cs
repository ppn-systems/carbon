// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Economy.Currency;
using Carbon.Application.World.WorldChat;

namespace Carbon.Application.World.Rift;

/// <summary>
/// Gold of cleared rifts that could not be paid when the boss fell: the member was disconnected (ADR-106 D6) or the wallet
/// had no room (ADR-120). The day's reward is taken then; the gold waits here, shared by the worlds of a server, until the
/// character is in one of them with room for it. It lives only as long as the server runs.
/// </summary>
internal sealed class RiftPayouts
{
    private readonly ConcurrentDictionary<Guid, Debt> _owed = new();

    // A further reward is news again: the player is told the new sum.
    public void Owe(Guid characterId, long gold) =>
        _owed.AddOrUpdate(characterId, new Debt(gold, Told: false), (_, before) => new Debt(before.Gold + gold, Told: false));

    /// <summary>Pays the members of this world who are owed. Call under the world lock.</summary>
    public void PayLocked(
        PlayerRegistry players, IBagLocks bags, ICharacterChanges changes, WorldChatService notices, OutboundTickBuffer outbound, ulong tick)
    {
        if (_owed.IsEmpty)
        {
            return;
        }

        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            Guid id = state.SourceCharacter.Id;
            if (!_owed.TryGetValue(id, out Debt debt) || bags.IsBagLocked(pair.Key))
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

            _ = state.Wallet.TryCredit(CurrencyKind.Gold, debt.Gold, CurrencyReason.Rift, tick);
            changes.MarkDirty(state, inventoryChanged: true);
            outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(pair.Key, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
        }
    }

    private readonly record struct Debt(long Gold, bool Told);
}
