// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Exchange;
using Carbon.Economy.Trading;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>The draft of an offer: what goes in and out, and that it never names more than the bag and purse hold.</summary>
public sealed class TradeOfferDraftTests
{
    private static readonly ItemSlot[] s_bag = [new(7, 5), default, new(8, 100_000, UpgradeLevel: 1)];

    [Fact]
    public void Put_AddsUpToTheStackAndTheWire()
    {
        TradeOfferDraft draft = new();
        draft.Start(s_bag, 100L, 0L, []);

        draft.TryPut(0, 2).Should().BeTrue();
        draft.TryPut(0, int.MaxValue).Should().BeTrue();
        draft.TryPut(0, 1).Should().BeFalse("the whole stack is in");
        draft.TryPut(1, 1).Should().BeFalse("the slot is empty");
        draft.TryPut(PlayerInventoryLayout.BagLimit, 1).Should().BeFalse();
        draft.TryPut(2, int.MaxValue).Should().BeTrue();

        draft.Lines.ToArray().Should().Equal(
            new PlayerTradeLine(0, s_bag[0]), new PlayerTradeLine(2, s_bag[2] with { Quantity = ushort.MaxValue }));
    }

    [Fact]
    public void Take_LowersALineAndDropsAnEmptyOne()
    {
        TradeOfferDraft draft = new();
        draft.Start(s_bag, 100L, 0L, [new(0, s_bag[0]), new(2, s_bag[2] with { Quantity = 3 })]);

        draft.TryTake(0, 1).Should().BeTrue();
        draft.TryTake(2, int.MaxValue).Should().BeTrue();
        draft.TryTake(2, 1).Should().BeFalse();

        draft.Lines.ToArray().Should().Equal(new PlayerTradeLine(0, s_bag[0] with { Quantity = 4 }));
    }

    [Fact]
    public void Start_SaysWhenItLeftSomethingOutOrTrimmedIt()
    {
        TradeOfferDraft draft = new();

        draft.Start(s_bag, 100L, 100L, [new(0, s_bag[0])]).Should().BeFalse("all of it is still covered");
        draft.Start(s_bag, 100L, 101L, []).Should().BeTrue("the purse holds less");
        draft.Start(s_bag, 100L, 0L, [new(0, s_bag[0] with { Quantity = 6 })]).Should().BeTrue("the stack is smaller");
        draft.Start(s_bag, 100L, 0L, [new(0, new ItemSlot(9, 1))]).Should().BeTrue("the slot holds another item");
        draft.TryTake(0, 1).Should().BeFalse();
    }

    [Fact]
    public void Gold_StaysBetweenNoneAndThePurse()
    {
        TradeOfferDraft draft = new();
        draft.Start(s_bag, 100L, 0L, []);

        draft.TryAddGold(-1L).Should().BeFalse();
        draft.TryAddGold(1_000L).Should().BeTrue();
        draft.Gold.Should().Be(100L);
        draft.TryAddGold(1L).Should().BeFalse();
        draft.TryClearGold().Should().BeTrue();
        draft.TryClearGold().Should().BeFalse();
        draft.Gold.Should().Be(0L);
    }

    [Fact]
    public void RandomHands_OverChangingBags_AlwaysPassTheCheck()
    {
        Random random = new(306);
        TradeOfferDraft draft = new();
        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.BagLimit];
        PlayerTradeLine[] offered = new PlayerTradeLine[TradeAgreement.MaxLines];
        PlayerTradeLine[] read = new PlayerTradeLine[TradeAgreement.MaxLines];
        int count = 0;
        long gold = 0L;
        long purse = 500L;
        for (int hand = 0; hand < 5_000; hand++)
        {
            // The bag and the purse change under the offer now and then.
            for (int change = hand == 0 ? bag.Length : random.Next(3) == 0 ? random.Next(4) : 0; change > 0; change--)
            {
                bag[random.Next(bag.Length)] = random.Next(4) == 0 ? default : new ItemSlot((uint)random.Next(1, 4), random.Next(1, 70_000));
                purse = random.Next(0, 1_000);
            }

            draft.Start(bag, purse, gold, offered.AsSpan(0, count));
            AssertPasses(draft, bag, purse, read);
            for (int move = random.Next(1, 8); move > 0; move--)
            {
                // The first slots are picked more often, so that lines are met again.
                int slot = random.Next(2) == 0 ? random.Next(12) : random.Next(-2, bag.Length + 2);
                int units = random.Next(3) == 0 ? int.MaxValue : random.Next(0, 5);
                int kind = random.Next(4);
                if (kind < 2)
                {
                    _ = draft.TryPut(slot, units);
                }
                else if (kind == 2)
                {
                    _ = draft.TryTake(slot, units);
                }
                else if (random.Next(5) == 0)
                {
                    _ = draft.TryClearGold();
                }
                else
                {
                    _ = draft.TryAddGold(random.Next(-200, 400));
                }

                AssertPasses(draft, bag, purse, read);
            }

            count = draft.Lines.Length;
            draft.Lines.CopyTo(offered);
            gold = draft.Gold;
        }
    }

    [Fact]
    public void AHand_AllocatesNothing()
    {
        TradeOfferDraft draft = new();
        PlayerTradeLine[] offered = [new(0, s_bag[0])];
        void Hand(int call)
        {
            draft.Start(s_bag, 100L, 1L, offered);
            _ = draft.TryPut(2, 1);
            _ = draft.TryTake(0, 1);
            _ = draft.TryAddGold(1L);
        }

        AllocationProbe.Measure(1_000, 100, Hand).Bytes.Should().Be(0);
    }

    private static void AssertPasses(TradeOfferDraft draft, ItemSlot[] bag, long purse, PlayerTradeLine[] read)
    {
        PlayerTradeOfferCheck.Read(bag, purse, draft.Gold, draft.Lines, read).Should().Be(PlayerTradeResult.None);
        read.AsSpan(0, draft.Lines.Length).SequenceEqual(draft.Lines).Should().BeTrue("a line is what the bag holds");
    }
}
