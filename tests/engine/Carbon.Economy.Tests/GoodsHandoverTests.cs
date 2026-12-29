// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Testing;
using System.Collections.Generic;
using System.Linq;
using Carbon.Economy.Currency;
using Carbon.Economy.Handover;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>The rule of a handover (ADR-182): each side empty, one stack or many, with and without gold, both endings.</summary>
public sealed class GoodsHandoverTests
{
    private const long Purse = 100L;
    private const long Cap = 1_000L;

    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    private static uint Log => s_rules.ItemCatalog.ResolveId("wood_log");

    private static uint Sword => s_rules.ItemCatalog.ResolveId("wood_sword");

    public enum Side
    {
        Nothing,
        OneStack,
        ManyStacks,
    }

    public static TheoryData<Side, Side, bool, bool> Sides()
    {
        TheoryData<Side, Side, bool, bool> data = [];
        foreach (Side leaving in new[] { Side.Nothing, Side.OneStack, Side.ManyStacks })
        {
            foreach (Side coming in new[] { Side.Nothing, Side.OneStack, Side.ManyStacks })
            {
                foreach (bool gold in new[] { false, true })
                {
                    data.Add(leaving, coming, gold, true);
                    data.Add(leaving, coming, gold, false);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Sides))]
    public void Handover_TakesWhatLeaves_AndGivesByItsEnding(Side leaving, Side coming, bool gold, bool committed)
    {
        InventoryContainer bag = Bag((0, new ItemSlot(Log, 10)), (1, new ItemSlot(Sword, 1)));
        Wallet purse = NewPurse();
        GoodsHandover handover = new()
        {
            Leaving = leaving switch
            {
                Side.OneStack => [new LeavingUnits(0, new ItemSlot(Log, 4))],
                Side.ManyStacks => [new LeavingUnits(0, new ItemSlot(Log, 10)), new LeavingUnits(1, new ItemSlot(Sword, 1))],
                Side.Nothing or _ => [],
            },
            Paid = gold ? [new GoldPayment(5L, CurrencyReason.MailPostage), new GoldPayment(20L, CurrencyReason.Mail, 7UL)] : [],
            Coming = coming switch
            {
                Side.OneStack => [new ItemSlot(Log, 3)],
                Side.ManyStacks => [new ItemSlot(Log, 3), new ItemSlot(Sword, 1)],
                Side.Nothing or _ => [],
            },
            ComingGold = gold ? 40L : 0L,
            ComingReason = CurrencyReason.Mail,
            CounterpartyId = 7UL,
        };

        handover.Refuse(bag, purse, s_rules).Should().BeNull();
        handover.GoldRoom.Should().Be(gold ? 65L : 0L);
        Dictionary<int, (uint, int)> before = Held(bag);
        handover.Take(bag, purse, 1UL);

        purse.Gold.Should().Be(gold ? Purse - 25L : Purse);
        Units(bag, Log).Should().Be(10 - (leaving == Side.OneStack ? 4 : leaving == Side.ManyStacks ? 10 : 0));
        Units(bag, Sword).Should().Be(leaving == Side.ManyStacks ? 0 : 1);
        if (leaving == Side.Nothing)
        {
            Held(bag).Should().Equal(before);
        }

        HandoverEnding ending = handover.Ending(committed);
        ending.Gold.Should().Be(!gold ? 0L : committed ? 40L : 25L);
        ending.Reason.Should().Be(committed ? CurrencyReason.Mail : CurrencyReason.Refund);
        ending.CounterpartyId.Should().Be(committed ? 7UL : 0UL);
        if (committed)
        {
            ending.Stacks.Should().Equal(handover.Coming);
            Enumerable.Range(0, ending.Stacks.Length).Select(ending.SlotOf).Should().OnlyContain(s => s == StackTransfer.AnySlot);
        }
        else
        {
            ending.Stacks.Should().Equal(handover.Leaving.Select(l => l.Stack));
            Enumerable.Range(0, ending.Stacks.Length).Select(ending.SlotOf).Should().Equal(handover.Leaving.Select(l => l.Slot));
        }

        InventoryContainer saved = Bag();
        for (int i = 0; i < bag.Capacity; i++)
        {
            saved.SetSlot(i, bag.GetSlot(i));
        }

        handover.PutComing(saved, s_rules).Should().BeTrue();
        Units(saved, Log).Should().Be(Units(bag, Log) + (coming == Side.Nothing ? 0 : 3));
        Units(saved, Sword).Should().Be(Units(bag, Sword) + (coming == Side.ManyStacks ? 1 : 0));
    }

    [Theory]
    [InlineData(9, 0, 0, 0L, 0L, HandoverRefusal.SlotChanged)] // fewer units than were seen
    [InlineData(10, 1, 0, 0L, 0L, HandoverRefusal.BagFull)]
    [InlineData(10, 0, 0, 101L, 0L, HandoverRefusal.NotEnoughGold)]
    [InlineData(10, 0, 60, 41L, 0L, HandoverRefusal.NotEnoughGold)] // two payments, each affordable alone
    [InlineData(10, 0, 0, 0L, 901L, HandoverRefusal.PurseFull)]
    [InlineData(9, 1, 0, 101L, 901L, HandoverRefusal.SlotChanged)] // the order the reasons are asked in
    [InlineData(10, 1, 0, 101L, 901L, HandoverRefusal.BagFull)]
    public void Refuse_WhatDoesNotFit_NamesTheFirstReason(
        int held, int fullBag, long first, long paid, long coming, HandoverRefusal expected)
    {
        InventoryContainer bag = Bag((0, new ItemSlot(Log, held)));
        for (int i = 1; fullBag == 1 && i < PlayerInventoryLayout.BagLimit; i++)
        {
            bag.SetSlot(i, new ItemSlot(Sword, 1));
        }

        Wallet purse = NewPurse();
        GoodsHandover handover = new()
        {
            Leaving = [new LeavingUnits(0, new ItemSlot(Log, 10))],
            Paid = [new GoldPayment(first, CurrencyReason.MailPostage), new GoldPayment(paid, CurrencyReason.Mail)],
            Coming = fullBag == 1 ? [new ItemSlot(Sword, 1)] : [],
            ComingGold = coming,
        };
        Dictionary<int, (uint, int)> before = Held(bag);

        handover.Refuse(bag, purse, s_rules).Should().Be(expected);

        Held(bag).Should().Equal(before, "asking changes nothing");
        purse.Gold.Should().Be(Purse);
    }

    [Fact]
    public void Take_SpendsInOrder_EachPaymentItsOwnLedgerLine()
    {
        CurrencyLedgerBuffer ledger = new(8);
        Wallet purse = new(1UL, Cap, Cap, ledger);
        purse.Restore(Purse, 0L, 0UL);
        GoodsHandover handover = new()
        {
            Paid = [new GoldPayment(5L, CurrencyReason.MailPostage), new GoldPayment(20L, CurrencyReason.Mail, 7UL)],
        };

        handover.Take(Bag(), purse, 3UL);

        purse.Gold.Should().Be(75L);
        List<(long Delta, CurrencyReason Reason, ulong Counterparty, ulong Tick)> lines = [];
        while (ledger.TryDrain(out CurrencyLedgerEntry line))
        {
            lines.Add((line.Delta, line.Reason, line.CounterpartyId, line.Tick));
        }

        lines.Should().Equal((-5L, CurrencyReason.MailPostage, 0UL, 3UL), (-20L, CurrencyReason.Mail, 7UL, 3UL));
    }

    private static Wallet NewPurse()
    {
        Wallet purse = new(1UL, Cap, Cap);
        purse.Restore(Purse, 0L, 0UL);
        return purse;
    }

    private static InventoryContainer Bag(params (int Slot, ItemSlot Item)[] items)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        foreach ((int slot, ItemSlot item) in items)
        {
            bag.SetSlot(slot, item);
        }

        return bag;
    }

    private static int Units(InventoryContainer bag, uint item) =>
        Enumerable.Range(0, bag.Capacity).Select(bag.GetSlot).Where(s => s.ItemId == item).Sum(s => s.Quantity);

    private static Dictionary<int, (uint, int)> Held(InventoryContainer bag) => Enumerable.Range(0, bag.Capacity)
        .Where(i => !bag.GetSlot(i).IsEmpty)
        .ToDictionary(i => i, i => (bag.GetSlot(i).ItemId, bag.GetSlot(i).Quantity));
}
