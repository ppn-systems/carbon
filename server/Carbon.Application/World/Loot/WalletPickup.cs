// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Progression.Rewards;

namespace Carbon.Application.World.Loot;

/// <summary>
/// A gold or diamond pile going into a wallet: credited, synced and saved. A pile the wallet cannot take whole (at its cap)
/// stays on the ground. Called only under the world lock.
/// </summary>
internal sealed class WalletPickup
{
    private readonly GroundLootBook _book;
    private readonly BagReplicator _replicator;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _changes;
    private readonly PartyGold _gold;

    /// <summary>Initializes a new instance of the <see cref="WalletPickup"/> class.</summary>
    /// <param name="book">What lies on the ground.</param>
    /// <param name="replicator">Tells the player what changed.</param>
    /// <param name="clock">The world clock.</param>
    /// <param name="changes">Told of the changed wallet.</param>
    /// <param name="gold">Splits a monster's gold with the party members near the pile (ADR-101 D5).</param>
    public WalletPickup(
        GroundLootBook book,
        BagReplicator replicator,
        IWorldClock clock,
        ICharacterChanges changes,
        PartyGold gold)
    {
        _book = book ?? throw new ArgumentNullException(nameof(book));
        _replicator = replicator;
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _changes = changes ?? throw new ArgumentNullException(nameof(changes));
        _gold = gold ?? throw new ArgumentNullException(nameof(gold));
    }

    /// <summary>Credits the pile to the wallet; <see langword="false"/> when the wallet does not take it.</summary>
    public bool TryTake(PlayerState state, in LocatedDrop located)
    {
        ArgumentNullException.ThrowIfNull(state);
        GroundDrop pile = located.Drop;
        // A monster's gold is split first, then each who takes a part adds what their own pearls give (ADR-198). The
        // carry of the gems is kept only when the wallet takes the gold.
        KillGains gains = state.KillGains;
        long credit = pile.Currency == CurrencyKind.Gold && pile.CreditReason == CurrencyReason.MonsterLoot
            ? gains.Gold(_gold.ShareLocked(state, located.Position, pile.CurrencyAmount))
            : pile.CurrencyAmount;
        if (!state.Wallet.TryCredit(pile.Currency, credit, pile.CreditReason, _clock.CurrentTick).IsOk)
        {
            return false;
        }

        state.KillGains = gains;
        _replicator.StageWallet(state);
        _changes.MarkDirty(state, inventoryChanged: true); // the new balance is saved with the character (ADR-012 D2)
        _book.Take(in located, 0);
        return true;
    }
}
