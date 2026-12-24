// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Economy.Currency;
using Carbon.Economy.Trading;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>The swap of a player trade (ADR-059): items first, gold last, all or nothing.</summary>
public sealed class PlayerTradeExchangeTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    private static uint Log => s_rules.ItemCatalog.TryGetByCode("wood_log", out ItemCatalogEntry? e) ? e.Id : 0U;

    private static uint Ore => s_rules.ItemCatalog.TryGetByCode("iron_ore", out ItemCatalogEntry? e) ? e.Id : 0U;

    [Fact]
    public void Swap_MovesItemsAndGoldAndNamesTheOtherSideInTheLedger()
    {
        RecordingLedger ledger = new();
        Party a = new(1, gold: 100, ledger, new ItemSlot(Log, 30));
        Party b = new(2, gold: 200, ledger, new ItemSlot(Ore, 5));

        Swap(a.Offer(30, (0, 10)), b.Offer(50, (0, 5))).Should().Be(PlayerTradeExchangeResult.Done);

        a.Count(Log).Should().Be(20);
        a.Count(Ore).Should().Be(5);
        b.Count(Log).Should().Be(10);
        b.Count(Ore).Should().Be(0);
        a.Wallet.Gold.Should().Be(120);
        b.Wallet.Gold.Should().Be(180);
        ledger.Entries.Should().OnlyContain(e => e.Reason == CurrencyReason.Trade && e.CounterpartyId == 3UL - e.OwnerId).And.HaveCount(4);
    }

    [Fact]
    public void Swap_WhenTheOfferedItemChanged_ChangesNothing()
    {
        Party a = new(1, gold: 100, null, new ItemSlot(Log, 30));
        Party b = new(2, gold: 100, null, new ItemSlot(Ore, 5));
        PlayerTradeExchangeSide offered = a.Offer(30, (0, 10));
        a.Bag.SetSlot(0, new ItemSlot(Log, 9));

        AssertRefused(offered, b.Offer(0, (0, 5)), PlayerTradeExchangeResult.OfferChanged, a, b);
    }

    [Theory]
    [InlineData(101L, 0L)]
    [InlineData(-1L, 0L)]
    public void Swap_WhenASideCannotPay_ChangesNothing(long goldA, long goldB)
    {
        Party a = new(1, gold: 100, null, new ItemSlot(Log, 30));
        Party b = new(2, gold: 100, null, new ItemSlot(Ore, 5));

        AssertRefused(a.Offer(goldA, (0, 10)), b.Offer(goldB, (0, 5)), PlayerTradeExchangeResult.GoldLimit, a, b);
    }

    [Fact]
    public void Swap_WhenABagHasNoRoom_PutsBothBagsBack()
    {
        Party a = new(1, gold: 100, null, new ItemSlot(Log, 30));
        Party b = new(2, gold: 100, null, new ItemSlot(Ore, 5));
        for (int i = 1; i < PlayerInventoryLayout.BagLimit; i++)
        {
            b.Bag.SetSlot(i, new ItemSlot(Ore, 1));
        }

        AssertRefused(a.Offer(10, (0, 10)), b.Offer(0), PlayerTradeExchangeResult.NoSpace, a, b);
    }

    [Fact]
    public void Swap_WhenTheGoldStepFailsAfterTheChecks_GivesEverythingBack()
    {
        Party a = new(1, gold: 100, null, new ItemSlot(Log, 30));
        Party b = new(2, gold: 100, null, new ItemSlot(Ore, 5));
        a.Wallet.ReserveGold(a.Wallet.GoldCap - a.Wallet.Gold);

        AssertRefused(a.Offer(10, (0, 10)), b.Offer(20, (0, 5)), PlayerTradeExchangeResult.GoldLimit, a, b);
    }

    [Fact]
    public void TryTransferGold_WithAWalletThatCannotPay_ReversesTheStepsAlreadyTaken()
    {
        RecordingLedger ledger = new();
        Party a = new(1, gold: 100, ledger);
        Party b = new(2, gold: 10, ledger);
        PlayerTradeExchangeSide sideA = a.Offer(40);
        PlayerTradeExchangeSide sideB = b.Offer(50);

        PlayerTradeExchange.TryTransferGold(in sideA, in sideB, tick: 1).Should().BeFalse();

        a.Wallet.Gold.Should().Be(100);
        b.Wallet.Gold.Should().Be(10);
        ledger.Entries.Select(e => e.Reason).Should().Equal(CurrencyReason.Trade, CurrencyReason.Refund);
    }

    private static PlayerTradeExchangeResult Swap(PlayerTradeExchangeSide a, PlayerTradeExchangeSide b) =>
        PlayerTradeExchange.Swap(in a, in b, new ItemSlot[a.Bag.Capacity], new ItemSlot[b.Bag.Capacity], s_rules, tick: 1);

    private static void AssertRefused(PlayerTradeExchangeSide a, PlayerTradeExchangeSide b, PlayerTradeExchangeResult expected, Party partyA, Party partyB)
    {
        ItemSlot[] bagA = [.. a.Bag.Slots];
        ItemSlot[] bagB = [.. b.Bag.Slots];
        long goldA = partyA.Wallet.Gold;
        long goldB = partyB.Wallet.Gold;

        Swap(a, b).Should().Be(expected);

        a.Bag.Slots.ToArray().Should().Equal(bagA);
        b.Bag.Slots.ToArray().Should().Equal(bagB);
        partyA.Wallet.Gold.Should().Be(goldA);
        partyB.Wallet.Gold.Should().Be(goldB);
    }

    private sealed class RecordingLedger : ICurrencyLedger
    {
        public List<CurrencyLedgerEntry> Entries { get; } = [];

        public void Record(in CurrencyLedgerEntry entry) => this.Entries.Add(entry);
    }

    private sealed class Party
    {
        private readonly ulong _id;

        public Party(ulong id, long gold, ICurrencyLedger? ledger, params ItemSlot[] items)
        {
            _id = id;
            this.Wallet = new Wallet(id, goldCap: 1_000, ledger: ledger);
            this.Wallet.Restore(gold, 0, 0);
            for (int i = 0; i < items.Length; i++)
            {
                this.Bag.SetSlot(i, items[i]);
            }
        }

        public InventoryContainer Bag { get; } = new(PlayerInventoryLayout.BagLimit);

        public Wallet Wallet { get; }

        public int Count(uint itemId) => this.Bag.CountItem(itemId);

        public PlayerTradeExchangeSide Offer(long gold, params (int Slot, int Units)[] lines) => new(
            this.Bag,
            this.Wallet,
            _id,
            [.. lines.Select(l => new PlayerTradeLine((ushort)l.Slot, this.Bag.GetSlot(l.Slot) with { Quantity = l.Units }))],
            gold);
    }
}
