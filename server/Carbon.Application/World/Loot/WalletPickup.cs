// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;

namespace Carbon.Application.World.Loot;

/// <summary>
/// A gold or diamond pile going into a wallet: credited, synced and saved. A pile the wallet cannot take whole (at its cap)
/// stays on the ground. Called only under the world lock.
/// </summary>
internal sealed class WalletPickup
{
    private readonly GroundLootBook _book;
    private readonly OutboundTickBuffer _outbound;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _changes;
    private readonly Func<PlayerState, Vector2, long, long> _shareGold;

    /// <summary>Initializes a new instance of the <see cref="WalletPickup"/> class.</summary>
    /// <param name="book">What lies on the ground.</param>
    /// <param name="outbound">Takes the new balance.</param>
    /// <param name="clock">The world clock.</param>
    /// <param name="changes">Told of the changed wallet.</param>
    /// <param name="shareGold">
    /// Splits a monster's gold with the party members near the pile and returns what the picker keeps (ADR-101 D5).
    /// </param>
    public WalletPickup(
        GroundLootBook book,
        OutboundTickBuffer outbound,
        IWorldClock clock,
        ICharacterChanges changes,
        Func<PlayerState, Vector2, long, long> shareGold)
    {
        _book = book ?? throw new ArgumentNullException(nameof(book));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _changes = changes ?? throw new ArgumentNullException(nameof(changes));
        _shareGold = shareGold ?? throw new ArgumentNullException(nameof(shareGold));
    }

    /// <summary>Credits the pile to the wallet; <see langword="false"/> when the wallet does not take it.</summary>
    public bool TryTake(PlayerState state, in LocatedDrop located)
    {
        ArgumentNullException.ThrowIfNull(state);
        GroundDrop pile = located.Drop;
        long credit = pile.Currency == CurrencyKind.Gold && pile.CreditReason == CurrencyReason.MonsterLoot
            ? _shareGold(state, located.Position, pile.CurrencyAmount)
            : pile.CurrencyAmount;
        if (!state.Wallet.TryCredit(pile.Currency, credit, pile.CreditReason, _clock.CurrentTick).IsOk)
        {
            return false;
        }

        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(state.Session.ConnectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
        _changes.MarkDirty(state, inventoryChanged: true); // the new balance is saved with the character (ADR-012 D2)
        _book.Take(in located, 0);
        return true;
    }
}
