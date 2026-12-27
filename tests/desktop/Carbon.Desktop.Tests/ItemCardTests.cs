// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud.Auction;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Mail;
using Carbon.Desktop.Hud.PlayerTrade;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Hud.Trade;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The full item card in the trader, chest and vault windows (prompt 90 task 1).</summary>
public sealed class ItemCardTests
{
    private const uint Sword = 3U;

    public enum Window
    {
        Trader,
        Chest,
        GuildVault,
        Auction,
        Mail,
        PlayerTrade,
    }

    [Fact]
    public async Task TraderCard_DropsTheCatalogValueAndKeepsEveryOtherLine()
    {
        RecordingWorldSession world = new();
        try
        {
            ItemSlot sword = new(Sword, 1, Durability: 100f);

            string[] full = CardText.Of(new ItemCard(), world, in sword);
            string[] beside = CardText.Of(new ItemCard(showValue: false), world, in sword);

            world.Items.Rules.ItemCatalog.TryGet(Sword, out ItemCatalogEntry? entry).Should().BeTrue();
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
            TraderView trader = TraderViews.Of(1UL, TraderKind.General, 1L, default, [3], [100], [1], [], [], false);
            TradeModalLayout layout = TradeModalLayout.For(1280, 720, 1, 0);

            TradeModalWidget.TryGetHovered(Center(layout.StockRow(0)), trader, world, 1280, 720, 0, out ItemSlot stock, out _, out _).Should().BeTrue();
            TradeModalWidget.TryGetHovered(Center(layout.BagCell(2)), trader, world, 1280, 720, 0, out ItemSlot carried, out _, out int carriedSlot).Should().BeTrue();
            TradeModalWidget.TryGetHovered(Center(layout.BagCell(3)), trader, world, 1280, 720, 0, out _, out _, out _).Should().BeFalse();
            stock.ItemId.Should().Be(Sword);
            stock.Durability.Should().BePositive("a bought piece is whole");
            carried.Durability.Should().Be(40f);
            carriedSlot.Should().Be(2);

            ItemSlot[] slots = new ItemSlot[ChestLayout.SingleChestSlots];
            slots[4] = new ItemSlot(Sword, 1, Durability: 7f);
            ChestView chest = new(0, 0, ChestLayout.SingleChestSlots, slots);
            new ChestModalWidget().TryGetHovered(Center(ChestLayout.For(1280, 720).SlotRect(4)), chest, world, 1280, 720, out ItemSlot stored, out _, out _).Should().BeTrue();
            stored.Durability.Should().Be(7f);
        }
        finally
        {
            await world.DisposeAsync();
        }
    }

    [Theory]
    [InlineData(Window.Trader)]
    [InlineData(Window.Chest)]
    [InlineData(Window.GuildVault)]
    [InlineData(Window.Auction)]
    [InlineData(Window.Mail)]
    [InlineData(Window.PlayerTrade)]
    public async Task HoveredWeapon_IsComparedWithTheHeldOne(Window window)
    {
        RecordingWorldSession world = new();
        try
        {
            uint other = world.Items.Rules.ItemCatalog.All.ToArray()
                .First(item => item.Id != Sword && world.Items.Rules.Items.TryGet(item.Id, out ItemArchetype? def) && def!.Category == ItemCategory.Weapon).Id;
            world[0] = new ItemSlot(Sword, 1, Durability: 100f);
            ItemSlot hovered = new(other, 1, Durability: 100f);

            (ItemSlot item, int slot) = Hover(window, world, in hovered);
            string[] lines = CardText.Of(new ItemCard(), world, in item, slot);

            item.ItemId.Should().Be(other);
            lines.Should().Contain(GameText.Format("tooltip.compare.header", new TextArg("name", NameOf(world, Sword))));
        }
        finally
        {
            await world.DisposeAsync();
        }
    }

    [Theory]
    [InlineData(Window.Trader)]
    [InlineData(Window.Chest)]
    [InlineData(Window.GuildVault)]
    [InlineData(Window.PlayerTrade)]
    public async Task HeldWeaponHoveredInTheBag_IsNotComparedWithItself(Window window)
    {
        RecordingWorldSession world = new();
        try
        {
            world[0] = new ItemSlot(Sword, 1, Durability: 100f);
            string header = GameText.Format("tooltip.compare.header", new TextArg("name", NameOf(world, Sword)));

            (ItemSlot item, int slot) = HoverBag(window, world);

            item.ItemId.Should().Be(Sword);
            slot.Should().Be(0);
            CardText.Of(new ItemCard(), world, in item, slot).Should().NotContain(header);
        }
        finally
        {
            await world.DisposeAsync();
        }
    }

    [Fact]
    public async Task CreativeCard_OfAnItemNumberedPastTheBag_IsNotCalledEquipped()
    {
        RecordingWorldSession world = new();
        try
        {
            uint id = world.Items.Rules.ItemCatalog.All.ToArray().First(item => item.Id >= PlayerInventoryLayout.BagLimit).Id;

            string[] lines = CardText.Of(new ItemCard(), world, new ItemSlot(id, 1));

            lines.Should().NotBeEmpty();
            lines.Should().NotContain(line => line.Contains(GameText.Get("tooltip.equipped")));
        }
        finally
        {
            await world.DisposeAsync();
        }
    }

    // The numbers a hint used to carry are read from the config the server sends.
    [Theory]
    [InlineData("enchant_scroll_greater", "tooltip.stat.max_gear_tier", "5")]
    [InlineData("forge_ward_scroll", "tooltip.stat.protects_from", "+5")]
    [InlineData("scroll_blade_mastery", "tooltip.stat.max_rank", "7")]
    public async Task ScrollCard_ShowsItsNumberAsAStat(string code, string label, string value)
    {
        MultiplayerSession world = new(new ServerOptions(), new PathOptions());
        try
        {
            world.Feature<GameConfigSession>().Apply(ShippedConfig.Catalog("items", "enhancement", "enchantments", "skills"));
            uint id = world.Items.Rules.ItemCatalog.All.ToArray().First(item => item.Code == code).Id;

            string[] lines = CardText.Of(new ItemCard(), world, new ItemSlot(id, 1));

            lines.Should().Contain(line => line.Contains(GameText.Get(label)) && line.Contains(value));
        }
        finally
        {
            await world.DisposeAsync();
        }
    }

    // The item and inventory slot a window hands its card for the cursor over the first cell of the bag it shows.
    private static (ItemSlot Item, int Slot) HoverBag(Window window, RecordingWorldSession world)
    {
        ItemSlot item = default;
        int slot = -1;
        bool found = false;
        switch (window)
        {
            case Window.Trader:
                TraderView trader = TraderViews.Of(1UL, TraderKind.General, 1L, default, [], [], [], [], [], false);
                found = TradeModalWidget.TryGetHovered(
                    Center(TradeModalLayout.For(1280, 720, 0, 0).BagCell(0)), trader, world, 1280, 720, 0, out item, out _, out slot);
                break;
            case Window.Chest:
                ChestView chest = new(0, 0, ChestLayout.SingleChestSlots, new ItemSlot[ChestLayout.SingleChestSlots]);
                found = new ChestModalWidget().TryGetHovered(
                    Center(ChestLayout.For(1280, 720).BagRect(0)), chest, world, 1280, 720, out item, out _, out slot);
                break;
            case Window.GuildVault:
                found = GuildVaultModalWidget.TryGetHovered(
                    Center(GuildVaultLayout.For(1280, 720).Bag.SlotRect(0)),
                    new GuildVaultContents(2, 54, 0L, 0L, 1L, 5, new ItemSlot[54], []), world, 1280, 720, out item, out _, out slot);
                break;
            case Window.PlayerTrade:
                PlayerTradeLayout layout = PlayerTradeLayout.For(1280, 720);
                PlayerTradeView offer = new(1U, PlayerTradePhase.Open, 2UL, "Ann", 1U, default, false, false, false, false, 0L, 0L, [], []);
                Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
                world.CopyInventorySlots(bag);
                found = PlayerTradeModalWidget.TryGetHovered(
                    offer, bag, in layout, Center(layout.Bag.SlotRect(0)), out item, out slot, out _);
                break;
            case Window.Auction:
            case Window.Mail:
            default:
                // These two show no bag beside their items.
                break;
        }

        found.Should().BeTrue(window.ToString());
        return (item, slot);
    }

    // The item and inventory slot each window hands its card for the cursor over one of that item.
    private static (ItemSlot Item, int Slot) Hover(Window window, RecordingWorldSession world, in ItemSlot hovered)
    {
        ItemSlot item = default;
        int slot = -1;
        bool found = false;
        switch (window)
        {
            case Window.Trader:
                TraderView trader = TraderViews.Of(1UL, TraderKind.General, 1L, default, [(ushort)hovered.ItemId], [100], [1], [], [], false);
                found = TradeModalWidget.TryGetHovered(
                    Center(TradeModalLayout.For(1280, 720, 1, 0).StockRow(0)), trader, world, 1280, 720, 0, out item, out _, out slot);
                break;
            case Window.Chest:
                ItemSlot[] chestSlots = new ItemSlot[ChestLayout.SingleChestSlots];
                chestSlots[0] = hovered;
                found = new ChestModalWidget().TryGetHovered(
                    Center(ChestLayout.For(1280, 720).SlotRect(0)), new ChestView(0, 0, ChestLayout.SingleChestSlots, chestSlots), world, 1280, 720,
                    out item, out _, out slot);
                break;
            case Window.GuildVault:
                ItemSlot[] vaultSlots = new ItemSlot[54];
                vaultSlots[0] = hovered;
                found = GuildVaultModalWidget.TryGetHovered(
                    Center(GuildVaultLayout.For(1280, 720).Rooms.SlotRect(0)), new GuildVaultContents(2, 54, 0L, 0L, 1L, 5, vaultSlots, []), world, 1280, 720,
                    out item, out _, out slot);
                break;
            case Window.Auction:
                AuctionLayout auctionLayout = AuctionLayout.For(1280, 720);
                AuctionContents auction = new(default, 0, 1, [new AuctionEntry(9UL, 50L, 60, "Ann", false, hovered)], [], []);
                found = AuctionTooltip.TryGetHovered(auction, new AuctionViewState(), world, 1280, 720, Center(auctionLayout.Found(0)), out item, out _, out _);
                break;
            case Window.Mail:
                MailLayout mailLayout = MailLayout.For(1280, 720);
                MailViewState view = new() { Selected = 3UL };
                MailContents mail = new(0, 1, [new MailEntry(3UL, true, false, "Ann", "hi", 0L, 60, [hovered])], 20L, 30L, 2, 100_000L);
                found = MailTooltip.TryGetHovered(mail, view, world, 1280, 720, Center(mailLayout.Attachments.SlotRect(0)), out item, out _, out _);
                break;
            case Window.PlayerTrade:
                PlayerTradeLayout layout = PlayerTradeLayout.For(1280, 720);

                // The partner's offer sits in their slot 0: it says nothing about mine, where the held weapon is.
                PlayerTradeView offer = new(
                    1U, PlayerTradePhase.Open, 2UL, "Ann", 1U, default, false, false, false, false, 0L, 0L, [], [new PlayerTradeLine(0, hovered)]);
                Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
                world.CopyInventorySlots(bag);
                found = PlayerTradeModalWidget.TryGetHovered(
                    offer, bag, in layout, Center(layout.Offer(mine: false).SlotRect(0)), out item, out slot, out _);
                break;
            default:
                break;
        }

        found.Should().BeTrue(window.ToString());
        return (item, slot);
    }

    private static string NameOf(RecordingWorldSession world, uint itemId)
    {
        world.Items.Rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry).Should().BeTrue();
        return GameText.ItemName(entry!.Code, world.Items.Rules.GetDisplayName(itemId));
    }

    private static Vector2 Center(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
}
