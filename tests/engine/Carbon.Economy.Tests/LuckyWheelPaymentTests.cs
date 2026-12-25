// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Economy.Currency;
using Carbon.Economy.LuckyWheel;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.LuckyWheel;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>The payment of a spin (ADR-082): what refuses it and in which order, and what it takes and gives.</summary>
public sealed class LuckyWheelPaymentTests
{
    private const long Cap = 1_000_000L;

    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    private static ItemRules Items => s_economy.ItemRules;

    private static LuckyWheelTable Wheel => Items.LuckyWheel;

    [Theory]
    [InlineData(1, 1)]
    [InlineData(10, 10)]
    public void Quote_OfASoldCount_PricesIt(byte spins, int ticketCost)
    {
        LuckyWheelRefusal refusal = LuckyWheelPayment.Quote(Items, s_economy.LuckyWheelOdds, spins, out LuckyWheelQuote quote);

        refusal.Should().Be(LuckyWheelRefusal.None);
        (quote.Spins, quote.TicketCost).Should().Be((spins, ticketCost));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(11)]
    public void Quote_OfAnUnsoldCount_IsRefused(byte spins) =>
        LuckyWheelPayment.Quote(Items, s_economy.LuckyWheelOdds, spins, out _).Should().Be(LuckyWheelRefusal.InvalidSpinCount);

    [Fact]
    public void Quote_WithoutOddsOrWheel_IsNotConfiguredBeforeTheCountIsRead()
    {
        ItemRules noWheel = new(Items.ItemCatalog, Items.RecipeCatalog, Items.Enhancement, Items.Repair, Items.Enchantments);

        LuckyWheelPayment.Quote(Items, odds: null, spins: 3, out _).Should().Be(LuckyWheelRefusal.NotConfigured);
        LuckyWheelPayment.Quote(noWheel, s_economy.LuckyWheelOdds, spins: 3, out _).Should().Be(LuckyWheelRefusal.NotConfigured);
    }

    // tickets, empty slots, gold room, diamond room, creative: the first that fails wins.
    [Theory]
    [InlineData(0, 0, 0L, 0L, false, LuckyWheelRefusal.MissingTickets)]
    [InlineData(9, 36, Cap, Cap, false, LuckyWheelRefusal.MissingTickets)]
    [InlineData(10, 9, Cap, Cap, false, LuckyWheelRefusal.None)]
    [InlineData(11, 9, 0L, 0L, false, LuckyWheelRefusal.BagFull)]
    [InlineData(0, 9, 0L, 0L, true, LuckyWheelRefusal.BagFull)]
    [InlineData(10, 10, 0L, Cap, false, LuckyWheelRefusal.WalletCapReached)]
    [InlineData(10, 10, Cap, 0L, false, LuckyWheelRefusal.WalletCapReached)]
    [InlineData(0, 10, Cap, Cap, true, LuckyWheelRefusal.None)]
    public void Pay_AsksTicketsThenBagThenPurse(
        int tickets, int emptySlots, long goldRoom, long diamondRoom, bool creative, LuckyWheelRefusal expected)
    {
        InventoryContainer bag = Bag(tickets, emptySlots);
        Wallet purse = Purse(goldRoom, diamondRoom);
        Span<ItemSlot> buffer = stackalloc ItemSlot[bag.Capacity];
        InventoryDraft draft = InventoryDraft.Begin(bag, buffer, bag.Capacity);
        DeterministicRandom random = Stream();

        LuckyWheelOutcome outcome = Pay(in draft, purse, spins: 10, creative, ref random);

        outcome.Refusal.Should().Be(expected);
        outcome.Wedges.Length.Should().Be(expected == LuckyWheelRefusal.None ? 10 : 0);
        DeterministicRandom untouched = Stream();
        (random.NextInt(0, int.MaxValue) == untouched.NextInt(0, int.MaxValue)).Should().Be(expected != LuckyWheelRefusal.None, "only a paid spin draws");
    }

    [Fact]
    public void Pay_WithJustEnoughRoomForTheLargestPrizes_IsNotRefused()
    {
        InventoryContainer bag = Bag(tickets: 10, emptySlots: 10);
        Wallet purse = Purse((long)Wheel.MaxGoldPerSpin * 10, (long)Wheel.MaxDiamondsPerSpin * 10);
        Span<ItemSlot> buffer = stackalloc ItemSlot[bag.Capacity];
        InventoryDraft draft = InventoryDraft.Begin(bag, buffer, bag.Capacity);
        DeterministicRandom random = Stream();

        Pay(in draft, purse, spins: 10, creative: false, ref random).Refusal.Should().Be(LuckyWheelRefusal.None);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public void Pay_OneShortOfTheLargestPrizeOfEveryRoll_ReachesTheWalletCap(int goldShort, int diamondShort)
    {
        InventoryContainer bag = Bag(tickets: 10, emptySlots: 10);
        Wallet purse = Purse(((long)Wheel.MaxGoldPerSpin * 10) - goldShort, ((long)Wheel.MaxDiamondsPerSpin * 10) - diamondShort);
        Span<ItemSlot> buffer = stackalloc ItemSlot[bag.Capacity];
        InventoryDraft draft = InventoryDraft.Begin(bag, buffer, bag.Capacity);
        DeterministicRandom random = Stream();

        Pay(in draft, purse, spins: 10, creative: false, ref random).Refusal.Should().Be(LuckyWheelRefusal.WalletCapReached);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Pay_DrawsTheStreamAndGivesEveryPrize_InTheDraftOnly(bool creative)
    {
        InventoryContainer bag = Bag(tickets: 25, emptySlots: 30);
        Wallet purse = Purse(Cap, Cap);
        Span<ItemSlot> buffer = stackalloc ItemSlot[bag.Capacity];
        InventoryDraft draft = InventoryDraft.Begin(bag, buffer, bag.Capacity);
        DeterministicRandom random = Stream();
        DeterministicRandom same = Stream();

        LuckyWheelOutcome outcome = Pay(in draft, purse, spins: 10, creative, ref random);

        long gold = 0L;
        long diamonds = 0L;
        Dictionary<uint, int> items = [];
        for (int spin = 0; spin < 10; spin++)
        {
            LuckyWheelWedge wedge = LuckyWheelRoller.Roll(Wheel, s_economy.LuckyWheelOdds!, ref same);
            outcome.Wedges.Span[spin].Should().Be(wedge.Index);
            gold += wedge.RewardKind == LuckyWheelRewardKind.Gold ? wedge.Amount : 0;
            diamonds += wedge.RewardKind == LuckyWheelRewardKind.Diamond ? wedge.Amount : 0;
            if (wedge.RewardKind == LuckyWheelRewardKind.Item)
            {
                items[wedge.ItemId] = items.GetValueOrDefault(wedge.ItemId) + wedge.Amount;
            }
        }

        (outcome.Gold, outcome.Diamonds).Should().Be((gold, diamonds));
        items.Should().NotBeEmpty();
        foreach ((uint itemId, int quantity) in items)
        {
            draft.Count(itemId).Should().Be(quantity);
        }

        draft.Count(Wheel.TicketItemId).Should().Be(creative ? 25 : 15);
        bag.CountItem(Wheel.TicketItemId).Should().Be(25, "the caller commits the draft");
        purse.Gold.Should().Be(long.MaxValue - Cap, "the caller credits the money");
    }

    private static LuckyWheelOutcome Pay(in InventoryDraft bag, Wallet purse, byte spins, bool creative, ref DeterministicRandom random)
    {
        LuckyWheelPayment.Quote(Items, s_economy.LuckyWheelOdds, spins, out LuckyWheelQuote quote).Should().Be(LuckyWheelRefusal.None);
        return LuckyWheelPayment.Pay(in quote, in bag, purse, creative, ref random);
    }

    private static DeterministicRandom Stream()
    {
        GameplayKey key = TestGameplayKeys.Key(0xA11CE5UL);
        return LuckyWheelRoller.CreateRandom(in key, tick: 42UL, ownerId: 1001UL, spinNonce: 7UL);
    }

    // A full bag of wood, but for the slots left empty and the one that holds the tickets.
    private static InventoryContainer Bag(int tickets, int emptySlots)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.BagLimit);
        uint wood = Items.ItemCatalog.ResolveId("wood_log");
        for (int i = 0; i < bag.Capacity - emptySlots; i++)
        {
            bag.SetSlot(i, i == 0 && tickets > 0 ? new ItemSlot(Wheel.TicketItemId, tickets) : new ItemSlot(wood, 1));
        }

        return bag;
    }

    private static Wallet Purse(long goldRoom, long diamondRoom)
    {
        Wallet purse = new(1UL, long.MaxValue, long.MaxValue);
        purse.TryCredit(CurrencyKind.Gold, long.MaxValue - goldRoom, CurrencyReason.LuckyWheel).IsOk.Should().BeTrue();
        purse.TryCredit(CurrencyKind.Diamond, long.MaxValue - diamondRoom, CurrencyReason.LuckyWheel).IsOk.Should().BeTrue();
        return purse;
    }
}
