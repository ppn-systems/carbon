// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Economy.Currency;

namespace Carbon.Application.World.Rift;

/// <summary>
/// Gold of cleared rifts whose member was disconnected when the boss fell (ADR-106 D6). The day's reward is taken then;
/// the gold waits here, shared by the worlds of a server, until the character is back in one of them. It lives only as
/// long as the server runs.
/// </summary>
internal sealed class RiftPayouts
{
    private readonly ConcurrentDictionary<Guid, long> _owed = new();

    public void Owe(Guid characterId, long gold) => _owed.AddOrUpdate(characterId, gold, (_, before) => before + gold);

    /// <summary>Pays the members of this world who are owed. Call under the world lock.</summary>
    public void PayLocked(PlayerRegistry players, IBagLocks bags, ICharacterChanges changes, OutboundTickBuffer outbound, ulong tick)
    {
        if (_owed.IsEmpty)
        {
            return;
        }

        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            Guid id = state.SourceCharacter.Id;
            if (!_owed.TryGetValue(id, out long gold) || bags.IsBagLocked(pair.Key) || !state.Wallet.CanReceive(CurrencyKind.Gold, gold) ||
                !_owed.TryRemove(new KeyValuePair<Guid, long>(id, gold)))
            {
                continue;
            }

            _ = state.Wallet.TryCredit(CurrencyKind.Gold, gold, CurrencyReason.Rift, tick);
            changes.MarkDirty(state, inventoryChanged: true);
            outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(pair.Key, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
        }
    }
}
