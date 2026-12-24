// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Hud.Trade;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The full item card in the trader, chest and vault windows (prompt 90 task 1).</summary>
public sealed class ItemHoverCardTests
{
    private const uint Sword = 3U;

    [Fact]
    public async Task TraderCard_DropsTheCatalogValueAndKeepsEveryOtherLine()
    {
        RecordingWorldSession world = new();
        try
        {
            ItemSlot sword = new(Sword, 1, Durability: 100f);

            string[] full = [.. new ItemHoverCard().Lines(world, in sword).Select(line => line.Text)];
            string[] beside = [.. new ItemHoverCard(showValue: false).Lines(world, in sword).Select(line => line.Text)];

            world.Items.Rules.ItemCatalog.TryGet(Sword, out Carbon.Items.Definitions.ItemCatalogEntry? entry).Should().BeTrue();
            entry!.BasePrice.Should().BePositive();
            full.Should().HaveCount(beside.Length + 1, "only the value line is left out beside a price");
            beside.Should().BeSubsetOf(full);
        }
        finally
        {
            await world.DisposeAsync();
        }
    }

    [Fact]
    public async Task TryGetHovered_FindsStockRowsBagCellsAndChestSlots()
    {
        RecordingWorldSession world = new();
        try
        {
            world[2] = new ItemSlot(Sword, 1, Durability: 40f);
            TraderView trader = new(1UL, TraderKind.General, 1L, default, [3], [100], [1], [1], [], [], false);
            TradeModalLayout layout = TradeModalLayout.BuildLayout(1280, 720, 1, 0);

            TradeModalWidget.TryGetHovered(Center(layout.StockRow(0)), trader, world, 1280, 720, 0, out ItemSlot stock, out _).Should().BeTrue();
            TradeModalWidget.TryGetHovered(Center(layout.BagCell(2)), trader, world, 1280, 720, 0, out ItemSlot carried, out _).Should().BeTrue();
            TradeModalWidget.TryGetHovered(Center(layout.BagCell(3)), trader, world, 1280, 720, 0, out _, out _).Should().BeFalse();
            stock.ItemId.Should().Be(Sword);
            stock.Durability.Should().BePositive("a bought piece is whole");
            carried.Durability.Should().Be(40f);

            ItemSlot[] slots = new ItemSlot[ChestLayout.SingleChestSlots];
            slots[4] = new ItemSlot(Sword, 1, Durability: 7f);
            ChestView chest = new(0, 0, ChestLayout.SingleChestSlots, slots);
            (float ox, float oy) = ChestLayout.Origin(1280, 720);
            ChestModalWidget.TryGetHovered(Center(ChestLayout.ChestSlotRect(ox, oy, 4)), chest, world, 1280, 720, out ItemSlot stored, out _).Should().BeTrue();
            stored.Durability.Should().Be(7f);
        }
        finally
        {
            await world.DisposeAsync();
        }
    }

    private static Vector2 Center(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
}
