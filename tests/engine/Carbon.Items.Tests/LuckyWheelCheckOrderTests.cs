// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Items.LuckyWheel;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>Which fault of a <c>lucky_wheel.json</c> is told first, and in what words.</summary>
public sealed class LuckyWheelCheckOrderTests
{
    private static readonly ItemCatalog s_items = ItemRules.LoadShippedDefaults().ItemCatalog;

    [Fact]
    public void Compile_FaultsMendedOneAtATime_AreToldInOrder()
    {
        LuckyWheelDocument document = new()
        {
            Version = 0,
            TicketItem = "no_such_ticket",
            SingleSpinCost = 0,
            Wedges = [],
        };
        Refused(document, "lucky_wheel.json version must be >= 1.");

        document.Version = 1;
        Refused(document, "lucky_wheel.json ticketItem 'no_such_ticket' must exist in items.json.");

        document.TicketItem = "lucky_spin_ticket";
        Refused(document, "lucky_wheel.json requires singleSpinCost >= 1, 2 <= multiSpinCount <= 20, and multiSpinCost >= 1.");

        document.SingleSpinCost = 1;
        Refused(document, "lucky_wheel.json wedges count must be between 6 and 24.");

        LuckyWheelWedgeDefinition wedge = new() { Id = 9, Code = string.Empty, Amount = 0, RewardKind = (LuckyWheelRewardKind)99 };
        document.Wedges = [wedge, .. Enumerable.Range(1, 5).Select(Gold)];
        Refused(document, "lucky_wheel.json wedge at index 0 must have id 0, found 9.");

        wedge.Id = 0;
        Refused(document, "lucky_wheel.json wedge code '' is empty or duplicated.");

        wedge.Code = "first";
        Refused(document, "lucky_wheel.json wedge 'first' requires a positive amount.");

        wedge.Amount = 1_000;
        Refused(document, "lucky_wheel.json wedge 'first' has an unknown rewardKind or rarity.");

        wedge.RewardKind = LuckyWheelRewardKind.Item;
        wedge.Item = "no_such_prize";
        Refused(document, "lucky_wheel.json wedge 'first' references unknown item 'no_such_prize'.");

        wedge.Item = "enchant_scroll_ancient";
        int maxStack = s_items.TryGetByCode(wedge.Item, out ItemCatalogEntry? prize) ? prize.MaxStack : 0;
        Refused(document, $"lucky_wheel.json wedge 'first' amount 1000 exceeds 'enchant_scroll_ancient' maxStack {maxStack}.");

        wedge.RewardKind = LuckyWheelRewardKind.Gold;
        Refused(document, "lucky_wheel.json currency wedge 'first' must not specify an item code.");

        wedge.Item = string.Empty;
        LuckyWheelTable.Compile(document, s_items).Wedges.Length.Should().Be(6);
    }

    private static LuckyWheelWedgeDefinition Gold(int id) =>
        new() { Id = id, Code = $"gold_{id}", RewardKind = LuckyWheelRewardKind.Gold, Amount = 100 };

    private static void Refused(LuckyWheelDocument document, string message)
    {
        Action act = () => LuckyWheelTable.Compile(document, s_items);
        act.Should().Throw<InvalidDataException>().WithMessage(message);
    }
}
