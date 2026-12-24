// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;
using Carbon.Items.Catalog;
using Carbon.Items.LuckyWheel;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>The one rule of what a spin needs from the bag (ADR-082 D4), asked by the server and the window.</summary>
public sealed class LuckyWheelSpinCheckTests
{
    private const int Slots = 12;

    private static readonly LuckyWheelTable s_table = ItemRules.LoadShippedDefaults().LuckyWheel;

    // tickets: the ticket stacks; filler: slots taken by another item; the rest is empty.
    [Theory]
    [InlineData(new int[0], 0, 1, 1, false, LuckyWheelSpinCheck.MissingTickets)]
    [InlineData(new[] { 9 }, 0, 10, 10, false, LuckyWheelSpinCheck.MissingTickets)]
    [InlineData(new[] { 1 }, 11, 1, 1, false, LuckyWheelSpinCheck.Ok)]
    [InlineData(new[] { 2 }, 11, 1, 1, false, LuckyWheelSpinCheck.BagFull)]
    [InlineData(new[] { 10 }, 3, 10, 10, false, LuckyWheelSpinCheck.BagFull)]
    [InlineData(new[] { 10 }, 2, 10, 10, false, LuckyWheelSpinCheck.Ok)]
    [InlineData(new[] { 4, 6 }, 2, 10, 10, false, LuckyWheelSpinCheck.Ok)]
    [InlineData(new[] { 4, 7 }, 2, 10, 10, false, LuckyWheelSpinCheck.BagFull)]
    [InlineData(new int[0], 11, 1, 1, true, LuckyWheelSpinCheck.Ok)]
    [InlineData(new[] { 1 }, 11, 1, 1, true, LuckyWheelSpinCheck.BagFull)]
    public void CheckSpin_AnswersFromTheTicketsAndTheSlotsLeft(int[] tickets, int filler, int cost, int spins, bool creative, LuckyWheelSpinCheck expected)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[Slots];
        slots.Clear();
        ArgumentNullException.ThrowIfNull(tickets);
        for (int i = 0; i < tickets.Length; i++)
        {
            slots[i] = new ItemSlot(s_table.TicketItemId, tickets[i]);
        }

        for (int i = 0; i < filler; i++)
        {
            slots[tickets.Length + i] = new ItemSlot(1, 1);
        }

        InventoryDraft bag = InventoryDraft.Begin(slots, stackalloc ItemSlot[Slots]);

        s_table.CheckSpin(in bag, cost, spins, creative).Should().Be(expected);
    }

    [Fact]
    public void CheckSpin_TakesTheTicketsFromTheDraftOnly()
    {
        ItemSlot[] slots = [new ItemSlot(s_table.TicketItemId, 12)];
        InventoryDraft bag = InventoryDraft.Begin(slots, new ItemSlot[1]);

        _ = s_table.CheckSpin(in bag, 10, 0, creative: false);

        bag.Count(s_table.TicketItemId).Should().Be(2);
        slots[0].Quantity.Should().Be(12);
    }

    [Fact]
    public void CheckSpin_AForgedSlotIsNoTicket()
    {
        ItemSlot[] slots = [new ItemSlot(s_table.TicketItemId, 5, UpgradeLevel: 1), ItemSlot.Empty];
        InventoryDraft bag = InventoryDraft.Begin(slots, new ItemSlot[2]);

        s_table.CheckSpin(in bag, 1, 1, creative: false).Should().Be(LuckyWheelSpinCheck.MissingTickets);
    }
}
