// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Traders;
using Carbon.Contracts.Items.Traders.S2C;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud.Trade;
using Carbon.Desktop.Ui.Controls;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The trade window stages trades and sends nothing until Sell or Buy is pressed (ADR-025 D18): a basket or cart only
/// reserves units in the UI, a commit sends exactly what is staged, changed prices need a re-confirm, and closing the
/// window returns everything.
/// </summary>
public sealed class TradeBasketTests
{
    private double _clock;

    // Every press is its own, later than a double click.
    private double Later() => _clock += 1.0;

    private const ulong Trader = 77UL;
    private const uint Crystal = 101U;
    private const uint Pelt = 102U;
    private const uint Sword = 3U;

    [Fact]
    public void AddFromBag_StagesUnitsButSendsNothing()
    {
        RecordingTraderSession session = new();
        TradeBasket basket = new();
        ItemSlot[] bag = Bag();

        basket.Sale.AddFromBag(0, bag[0], View(), wholeStack: false).Should().BeTrue();
        basket.Sale.AddFromBag(0, bag[0], View(), wholeStack: false).Should().BeTrue();
        basket.Sale.AddFromBag(1, bag[1], View(), wholeStack: true).Should().BeTrue();

        session.Sent.Should().BeEmpty("staging never reaches the server, so its wallet and bag cannot change");
        basket.Sale.ReservedAt(0).Should().Be(2);
        basket.Sale.ReservedAt(1).Should().Be(20, "Shift moves the whole stack");
        basket.Sale.Total.Should().Be((2 * 5) + (20 * 2));
        bag[0].Should().Be(new ItemSlot(Crystal, 10), "the local bag is the server's; reserving does not edit it");
    }

    [Fact]
    public void PressSell_SendsExactlyTheStagedLinesAndTotal_AndASuccessEmptiesTheBasket()
    {
        RecordingTraderSession session = new();
        TradeBasket basket = new();
        ItemSlot[] bag = Bag();
        basket.Sale.AddFromBag(0, bag[0], View(), wholeStack: false);
        basket.Sale.Adjust(0, 6, bag[0]).Should().BeTrue();
        basket.Sale.AddFromBag(1, bag[1], View(), wholeStack: true);

        basket.Sale.Press(session, Trader, this.Later()).Should().Be(TradeBasketStep.Sent);

        session.Sent.Should().ContainSingle();
        RecordingTraderSession.Batch sent = session.Sent[0];
        sent.Sell.Should().BeTrue();
        sent.Lines.Should().Equal(new TradeBasketLine(0, Crystal, 7, 5), new TradeBasketLine(1, Pelt, 20, 2));
        sent.ExpectedGold.Should().Be((7 * 5) + (20 * 2));
        basket.Sale.Press(session, Trader, this.Later()).Should().Be(TradeBasketStep.Busy, "one basket at a time");

        basket.Apply(new TradeBatchReply(Trader, TradeBatchKind.Sell, OpStatus.Ok, TradeBatchError.None, TradeWithTraderReply.NoLine));
        basket.Sale.Lines.Should().BeEmpty("a sold basket is done");
    }

    [Fact]
    public void Apply_RefusedBasket_KeepsEveryLine()
    {
        RecordingTraderSession session = new();
        TradeBasket basket = new();
        ItemSlot[] bag = Bag();
        basket.Sale.AddFromBag(1, bag[1], View(), wholeStack: true);
        basket.Sale.Press(session, Trader, this.Later());

        basket.Apply(new TradeBatchReply(Trader, TradeBatchKind.Sell, OpStatus.Conflict, TradeBatchError.BagChanged, 0));

        basket.Sale.Lines.Should().ContainSingle().Which.Quantity.Should().Be(20, "nothing was sold, so nothing leaves the basket");
        basket.Sale.IsPending.Should().BeFalse();
    }

    [Fact]
    public void Sync_NewStockChangesASellPrice_RequiresAReconfirmBeforeSending()
    {
        RecordingTraderSession session = new();
        TradeBasket basket = new();
        ItemSlot[] bag = Bag();
        TraderView before = View();
        basket.Sale.AddFromBag(1, bag[1], before, wholeStack: true);
        basket.Sync(before, bag);

        basket.Sync(View(peltPrice: 3), bag);

        basket.Sale.PricesChanged.Should().BeTrue();
        basket.Sale.Total.Should().Be(60, "the basket shows the new price");
        basket.Sale.Press(session, Trader, this.Later()).Should().Be(TradeBasketStep.ConfirmPrices);
        session.Sent.Should().BeEmpty("the first press only accepts the new total");
        basket.Sale.Press(session, Trader, this.Later()).Should().Be(TradeBasketStep.Sent);
        session.Sent[0].ExpectedGold.Should().Be(60, "the confirmed total is the new one");
    }

    [Fact]
    public void Apply_ServerSaysPricesChanged_RequiresAReconfirm()
    {
        RecordingTraderSession session = new();
        TradeBasket basket = new();
        ItemSlot[] bag = Bag();
        basket.Sale.AddFromBag(1, bag[1], View(), wholeStack: true);
        basket.Sale.Press(session, Trader, this.Later());

        basket.Apply(new TradeBatchReply(Trader, TradeBatchKind.Sell, OpStatus.Conflict, TradeBatchError.PricesChanged, TradeWithTraderReply.NoLine));

        basket.Sale.Press(session, Trader, this.Later()).Should().Be(TradeBasketStep.ConfirmPrices);
        session.Sent.Should().ContainSingle("the refused batch only");
    }

    [Fact]
    public void Sync_OwnSuccessfulSaleArrivesBeforeItsAnswer_IsNotAPriceChange()
    {
        RecordingTraderSession session = new();
        TradeBasket basket = new();
        ItemSlot[] bag = Bag();
        basket.Sale.AddFromBag(1, bag[1], View(), wholeStack: true);
        basket.Sync(View(), bag);
        basket.Sale.Press(session, Trader, this.Later());

        // The stock pushed by the sale itself no longer lists the pelts: that is the sale, not a price change.
        basket.Sync(View(peltPrice: 0), bag);
        basket.Apply(new TradeBatchReply(Trader, TradeBatchKind.Sell, OpStatus.Ok, TradeBatchError.None, TradeWithTraderReply.NoLine));

        basket.Sale.PricesChanged.Should().BeFalse();
        basket.Sale.Lines.Should().BeEmpty();
    }

    [Fact]
    public void PressSell_EnhancedItem_WarnsOnceBeforeSending()
    {
        RecordingTraderSession session = new();
        TradeBasket basket = new();
        ItemSlot[] bag = Bag();
        basket.Sale.AddFromBag(2, bag[2], View(), wholeStack: false).Should().BeTrue();

        basket.Sale.Warnings.NeedsEnhancedConfirm.Should().BeTrue();
        basket.Sale.Press(session, Trader, this.Later()).Should().Be(TradeBasketStep.ConfirmEnhanced);
        session.Sent.Should().BeEmpty("an enhanced item is never sold on the first press");
        basket.Sale.Press(session, Trader, this.Later()).Should().Be(TradeBasketStep.Sent);
        session.Sent[0].Lines[0].UpgradeLevel.Should().Be(4);
    }

    [Fact]
    public void AddFromBag_EquipmentOrUnsellableOrFullyReserved_IsRefused()
    {
        TradeBasket basket = new();
        ItemSlot[] bag = Bag();

        basket.Sale.AddFromBag(PlayerInventoryLayout.HeadSlot, new ItemSlot(Sword, 1, 9UL), View(), wholeStack: false).Should().BeFalse("equipped items cannot be added");
        basket.Sale.AddFromBag(3, bag[3], View(), wholeStack: false).Should().BeFalse("the trader does not buy it");
        basket.Sale.AddFromBag(1, bag[1], View(), wholeStack: true).Should().BeTrue();
        basket.Sale.AddFromBag(1, bag[1], View(), wholeStack: false).Should().BeFalse("all 20 are already in the basket");
        basket.Sale.Adjust(0, 5, bag[1]).Should().BeTrue();
        basket.Sale.ReservedAt(1).Should().Be(20, "the quantity control stops at the stack");
    }

    [Fact]
    public void BuyCart_StagesWithoutSending_ThenBuysExactlyTheCart()
    {
        RecordingTraderSession session = new();
        TradeBasket basket = new();
        TraderView view = View();

        basket.Cart.AddFromStock(0, view, 1).Should().BeTrue();
        basket.Cart.AddFromStock(1, view, 5).Should().BeTrue();
        basket.Cart.AddFromStock(1, view, 5).Should().BeTrue();
        session.Sent.Should().BeEmpty();
        basket.Cart.InCartAt(1).Should().Be(8, "only 8 are left");

        basket.Cart.Press(session, view, gold: 10, now: this.Later()).Should().Be(TradeBasketStep.NotEnoughGold);
        session.Sent.Should().BeEmpty("a cart the wallet cannot pay is not sent");
        basket.Cart.Press(session, view, gold: 1_000, now: this.Later()).Should().Be(TradeBasketStep.Sent);

        RecordingTraderSession.Batch sent = session.Sent[0];
        sent.Sell.Should().BeFalse();
        sent.Epoch.Should().Be(view.Epoch);
        sent.Lines.Should().Equal(new TradeBasketLine(0, 201U, 1, 40), new TradeBasketLine(1, 202U, 8, 12));
        sent.ExpectedGold.Should().Be(40 + (8 * 12));
        basket.Apply(new TradeBatchReply(Trader, TradeBatchKind.Buy, OpStatus.Ok, TradeBatchError.None, TradeWithTraderReply.NoLine));
        basket.Cart.Lines.Should().BeEmpty();
    }

    [Fact]
    public void Sync_TraderRestocksWhileTheCartIsOpen_RequiresAReconfirm()
    {
        RecordingTraderSession session = new();
        TradeBasket basket = new();
        TraderView view = View();
        basket.Cart.AddFromStock(0, view, 1);
        basket.Sync(view, Bag());

        TraderView restocked = View() with { Epoch = view.Epoch + 1 };
        basket.Sync(restocked, Bag());

        basket.Cart.PricesChanged.Should().BeTrue("a restock may have changed what the cart buys");
        basket.Cart.Press(session, restocked, 1_000, now: this.Later()).Should().Be(TradeBasketStep.ConfirmPrices);
        basket.Cart.Press(session, restocked, 1_000, now: _clock + 0.1).Should().Be(TradeBasketStep.Nothing, "a double click is one press");
        session.Sent.Should().BeEmpty();
        basket.Cart.Press(session, restocked, 1_000, now: this.Later()).Should().Be(TradeBasketStep.Sent);
        session.Sent[0].Epoch.Should().Be(restocked.Epoch, "the cart is confirmed against the new restock");
    }

    [Fact]
    public void Controller_ShiftClickOnABagItem_MovesTheStackToTheBasketAndSellsNothing()
    {
        RecordingTraderSession session = new();
        TradeGestures window = new(new TradeBasket());
        ItemSlot[] bag = Bag();
        TradeWindowHit pelt = new(TradeWindowTarget.Bag, 1);

        Frame(window, pelt, pressed: true, down: true, shift: true, Vector2.Zero, bag, session);
        Frame(window, pelt, pressed: false, down: false, shift: true, Vector2.Zero, bag, session);

        session.Sent.Should().BeEmpty("Shift+click used to sell the whole stack at once; now it only stages it");
        window.Basket.Sale.ReservedAt(1).Should().Be(20);
    }

    [Fact]
    public void Controller_DragABagItemOntoToSell_MovesTheWholeStack_DropElsewhereMovesNothing()
    {
        RecordingTraderSession session = new();
        TradeGestures window = new(new TradeBasket());
        ItemSlot[] bag = Bag();
        TradeWindowHit crystal = new(TradeWindowTarget.Bag, 0);

        Frame(window, crystal, pressed: true, down: true, shift: false, Vector2.Zero, bag, session);
        Frame(window, TradeWindowHit.None, pressed: false, down: true, shift: false, new Vector2(40f, 0f), bag, session);
        window.DraggedSlot.Should().Be(0);
        Frame(window, TradeWindowHit.None, pressed: false, down: false, shift: false, new Vector2(40f, 0f), bag, session);
        window.Basket.Sale.Lines.Should().BeEmpty("a drop outside the basket moves nothing");

        Frame(window, crystal, pressed: true, down: true, shift: false, Vector2.Zero, bag, session);
        Frame(window, new TradeWindowHit(TradeWindowTarget.SellArea), pressed: false, down: true, shift: false, new Vector2(0f, 300f), bag, session);
        Frame(window, new TradeWindowHit(TradeWindowTarget.SellArea), pressed: false, down: false, shift: false, new Vector2(0f, 300f), bag, session);

        window.Basket.Sale.ReservedAt(0).Should().Be(10, "a drop on To sell moves the whole stack");
        session.Sent.Should().BeEmpty();
    }

    [Fact]
    public void Controller_ClickOnAStockRowAndOnSell_StagesThenSendsOnlyOnTheButton()
    {
        RecordingTraderSession session = new();
        TradeGestures window = new(new TradeBasket());
        ItemSlot[] bag = Bag();

        Frame(window, new TradeWindowHit(TradeWindowTarget.Stock, 1), pressed: true, down: true, shift: true, Vector2.Zero, bag, session);
        Frame(window, new TradeWindowHit(TradeWindowTarget.Bag, 0), pressed: true, down: true, shift: false, Vector2.Zero, bag, session);
        Frame(window, new TradeWindowHit(TradeWindowTarget.Bag, 0), pressed: false, down: false, shift: false, Vector2.Zero, bag, session);
        session.Sent.Should().BeEmpty("clicks on stock and bag only stage");
        window.Basket.Cart.InCartAt(1).Should().Be(TradeGestures.BulkBuy);
        window.Basket.Sale.ReservedAt(0).Should().Be(1);

        Frame(window, new TradeWindowHit(TradeWindowTarget.SellButton), pressed: true, down: true, shift: false, Vector2.Zero, bag, session);

        session.Sent.Should().ContainSingle().Which.Sell.Should().BeTrue("Sell commits the basket, not the cart");
    }

    [Fact]
    public void Controller_WindowClosesOrPlayerWalksAway_ReturnsEverythingAndSendsNothing()
    {
        RecordingTraderSession session = new();
        TradeGestures window = new(new TradeBasket());
        ItemSlot[] bag = Bag();
        window.Basket.Sale.AddFromBag(1, bag[1], View(), wholeStack: true);
        window.Basket.Cart.AddFromStock(0, View(), 1);
        window.Sync(View(), bag, session);

        window.Sync(active: null, bag, session);

        window.Basket.IsEmpty.Should().BeTrue("closing the window returns the basket and empties the cart");
        window.Basket.Sale.ReservedAt(1).Should().Be(0);
        session.Sent.Should().BeEmpty("nothing was ever on the server, so nothing needs undoing");
    }

    [Fact]
    public void Controller_Sync_AppliesTheServersAnswer()
    {
        RecordingTraderSession session = new();
        TradeGestures window = new(new TradeBasket());
        ItemSlot[] bag = Bag();
        window.Basket.Sale.AddFromBag(1, bag[1], View(), wholeStack: true);
        window.Basket.Sale.Press(session, Trader, this.Later());
        session.Replies.Enqueue(new TradeBatchReply(Trader, TradeBatchKind.Sell, OpStatus.Ok, TradeBatchError.None, TradeWithTraderReply.NoLine));

        window.Sync(View(), bag, session);

        window.Basket.Sale.Lines.Should().BeEmpty();
        window.Basket.Sale.IsPending.Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PressSell_EnchantedOrGemmedPieceWithoutAForgeLevel_AsksForAConfirmFirst(bool enchanted)
    {
        RecordingTraderSession session = new();
        TradeBasket basket = new();
        ItemSlot[] bag = Bag();
        bag[2] = enchanted
            ? new ItemSlot(Sword, 1, Enchantments: new ItemEnchantments(0x0201UL, 1))
            : new ItemSlot(Sword, 1, Sockets: new ItemSockets(1));
        basket.Sale.AddFromBag(2, bag[2], View(), wholeStack: false).Should().BeTrue();

        basket.Sale.Press(session, Trader, this.Later()).Should().Be(TradeBasketStep.ConfirmEnhanced);
        session.Sent.Should().BeEmpty();
        basket.Sale.Press(session, Trader, this.Later()).Should().Be(TradeBasketStep.Sent);
    }

    [Fact]
    public void Sync_StagedPieceGainsAGem_AsksForAConfirmAgain()
    {
        RecordingTraderSession session = new();
        TradeBasket basket = new();
        ItemSlot[] bag = Bag();
        bag[2] = new ItemSlot(Sword, 1);
        basket.Sale.AddFromBag(2, bag[2], View(), wholeStack: false);
        bag[2] = bag[2] with { Sockets = new ItemSockets(1) };

        basket.Sync(View(), bag);

        basket.Sale.Press(session, Trader, this.Later()).Should().Be(TradeBasketStep.ConfirmEnhanced);
    }

    [Fact]
    public void AddRawMaterials_StagesBackpackResourcesAndLeavesTheHotbarAndGearAlone()
    {
        const uint Wood = 4U;
        ItemRules rules = new SyncedItemCatalog().Rules;
        TraderView trader = View() with { SellPrices = TraderViews.Prices([(ushort)Wood, (ushort)Sword], [2, 30]) };
        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        bag[0] = new ItemSlot(Wood, 5);
        bag[12] = new ItemSlot(Wood, 7);
        bag[13] = new ItemSlot(Sword, 1);
        TradeBasket basket = new();

        basket.Sale.AddRawMaterials(bag, trader, rules).Should().Be(1);

        basket.Sale.Lines.Should().Equal(new TradeBasketLine(12, Wood, 7, 2));
    }

    [Fact]
    public void AddRawMaterials_LeavesGemsScrollsTokensSeedsTrophiesAndRareGoods()
    {
        const ushort WoodLog = 4;
        const ushort IronOre = 6;
        ushort[] kept = [388, 263, 462, 408, 351, 255]; // Ruby I, Cleansing Scroll, Moon Coin, Wheat Seed, Warchief Banner, Gold Ingot
        ushort[] all = [.. kept, IronOre, WoodLog];
        TraderView trader = View() with { SellPrices = TraderViews.Prices(all, [1, 1, 1, 1, 1, 1, 1, 1]) };
        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        for (int i = 0; i < all.Length; i++)
        {
            bag[PlayerInventoryLayout.HotbarCount + i] = new ItemSlot(all[i], 1);
        }

        TradeBasket basket = new();

        basket.Sale.AddRawMaterials(bag, trader, new SyncedItemCatalog().Rules).Should().Be(2);

        basket.Sale.Lines.Select(line => (ushort)line.ItemId).Should().Equal(IronOre, WoodLog);
    }

    [Fact]
    public void ScrollSell_AfterLinesWereRemoved_MovesFromTheLastPage()
    {
        TradeBasket basket = new();
        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        for (int i = 0; i < 6; i++)
        {
            bag[i] = new ItemSlot(Pelt, 1);
            basket.Sale.AddFromBag(i, bag[i], View(), wholeStack: true);
        }

        basket.Sale.ScrollBy(10, 3);
        basket.Sale.Adjust(5, -1, bag[5]);
        basket.Sale.Adjust(4, -1, bag[4]);

        basket.Sale.ScrollBy(-1, 3);

        basket.Sale.Scroll.Should().Be(0);
    }

    [Fact]
    public async System.Threading.Tasks.Task EveryBasketLine_CanBeScrolledToAndEdited()
    {
        TradeBasket basket = new();
        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        for (int i = 0; i < 7; i++)
        {
            bag[i] = new ItemSlot(Pelt, 2);
            basket.Sale.AddFromBag(i, bag[i], View(), wholeStack: true);
        }

        basket.Sale.ScrollBy(10, TradeModalLayout.MaxSaleRows);
        basket.Sale.Scroll.Should().Be(2, "the last page stays full");
        TradeModalLayout layout = TradeModalLayout.For(1280, 720, 2, 0, basket.Sale.Lines.Count, basket.Sale.Scroll);
        RectangleF row = layout.SaleRow(2);
        RectangleF stepper = TradeModalLayout.SaleStepper(in row);
        RectangleF minus = UiStepper.MinusRect(in stepper);
        RecordingWorldSession world = new();
        try
        {
            for (int i = 0; i < bag.Length; i++)
            {
                world[i] = bag[i];
            }

            TradeWindowHit hit = TradeModalWidget.HitTest(new Vector2(minus.X + 2f, minus.Y + 2f), View(), basket, world, 1280, 720);

            hit.Should().Be(new TradeWindowHit(TradeWindowTarget.SellMinus, 4));
        }
        finally
        {
            await world.DisposeAsync();
        }
    }

    private static void Frame(TradeGestures window, TradeWindowHit hit, bool pressed, bool down, bool shift, Vector2 mouse, ItemSlot[] bag, RecordingTraderSession session) =>
        _ = window.Handle(hit, pressed, down, shift, mouse, bag, View(), 1_000L, session);

    [Fact]
    public void AddRawMaterials_LeavesFavouritesInTheBagButTheyStillStageByHand()
    {
        const uint Wood = 4U;
        SyncedItemCatalog items = new();
        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        bag[PlayerInventoryLayout.HotbarCount] = new ItemSlot(Wood, 7);
        TraderView trader = View() with { SellPrices = TraderViews.Prices([(ushort)Wood], [2]) };

        new TradeBasket().Sale.AddRawMaterials(bag, trader, items.Rules).Should().Be(1, "wood is a raw material");
        TradeBasket basket = new(static id => id == Wood);
        basket.Sale.AddRawMaterials(bag, trader, items.Rules).Should().Be(0);
        basket.Sale.Lines.Should().BeEmpty();

        basket.Sale.AddFromBag(PlayerInventoryLayout.HotbarCount, bag[PlayerInventoryLayout.HotbarCount], trader, wholeStack: true).Should().BeTrue();
    }

    [Fact]
    public void PressSell_Favourite_AsksOnceAndThenSends()
    {
        RecordingTraderSession session = new();
        TradeBasket basket = new(static id => id == Crystal);
        ItemSlot[] bag = Bag();
        basket.Sale.AddFromBag(0, bag[0], View(), wholeStack: true).Should().BeTrue();

        basket.Sale.Warnings.NeedsFavoriteConfirm.Should().BeTrue();
        basket.Sale.Press(session, Trader, now: this.Later()).Should().Be(TradeBasketStep.ConfirmFavorite);
        session.Sent.Should().BeEmpty();
        basket.Sale.Press(session, Trader, now: this.Later()).Should().Be(TradeBasketStep.Sent);
        session.Sent.Should().ContainSingle();
    }

    [Fact]
    public void PressSell_SameFavouriteBasketStagedAgain_AsksAgain()
    {
        RecordingTraderSession session = new();
        TradeBasket basket = new(static id => id == Crystal);
        ItemSlot[] bag = Bag();
        basket.Sale.AddFromBag(0, bag[0], View(), wholeStack: true).Should().BeTrue();
        basket.Sale.Press(session, Trader, now: this.Later()).Should().Be(TradeBasketStep.ConfirmFavorite);
        basket.Sale.Press(session, Trader, now: this.Later()).Should().Be(TradeBasketStep.Sent);
        basket.Apply(new TradeBatchReply(Trader, TradeBatchKind.Sell, OpStatus.Ok, TradeBatchError.None, TradeWithTraderReply.NoLine));

        basket.Sale.AddFromBag(0, bag[0], View(), wholeStack: true).Should().BeTrue();

        basket.Sale.Press(session, Trader, now: this.Later()).Should().Be(TradeBasketStep.ConfirmFavorite);
        session.Sent.Should().ContainSingle();
    }

    [Fact]
    public void PressSell_MarkedAfterAnUnrelatedConfirmation_StillAsks()
    {
        RecordingTraderSession session = new();
        bool marked = false;
        TradeBasket basket = new(id => marked && id == Sword);
        ItemSlot[] bag = Bag();
        basket.Sale.AddFromBag(2, bag[2], View(), wholeStack: true).Should().BeTrue();
        basket.Sale.Press(session, Trader, now: this.Later()).Should().Be(TradeBasketStep.ConfirmEnhanced);

        marked = true;

        basket.Sale.Press(session, Trader, now: this.Later()).Should().Be(TradeBasketStep.ConfirmFavorite);
    }

    [Fact]
    public void PressSell_EnhancedFavourite_IsOneQuestion()
    {
        RecordingTraderSession session = new();
        TradeBasket basket = new(static id => id == Sword);
        ItemSlot[] bag = Bag();
        basket.Sale.AddFromBag(2, bag[2], View(), wholeStack: true).Should().BeTrue();

        basket.Sale.Press(session, Trader, now: this.Later()).Should().Be(TradeBasketStep.ConfirmFavorite);
        basket.Sale.Press(session, Trader, now: this.Later()).Should().Be(TradeBasketStep.Sent);
    }

    // Bag: 10 crystals (5 gold each), 20 pelts (2 each), a +4 sword (30) and a stone the trader does not buy.
    private static ItemSlot[] Bag()
    {
        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        bag[0] = new ItemSlot(Crystal, 10);
        bag[1] = new ItemSlot(Pelt, 20);
        bag[2] = new ItemSlot(Sword, 1, 42UL, 100f, UpgradeLevel: 4);
        bag[3] = new ItemSlot(999U, 3);
        return bag;
    }

    private static TraderView View(int peltPrice = 2) => new(
        Trader,
        TraderKind.Merchant,
        Epoch: 12,
        DateTimeOffset.UnixEpoch,
        Offers:
        [
            new TraderOfferWire { ItemId = 201, UnitPrice = 40, Remaining = 4 },
            new TraderOfferWire { ItemId = 202, UnitPrice = 12, Remaining = 8 },
        ],
        SellPrices: peltPrice > 0 ? [Price(Crystal, 5), Price(Pelt, peltPrice), Price(Sword, 30)] : [Price(Crystal, 5), Price(Sword, 30)],
        CanRepair: false);

    private static TraderPriceWire Price(uint item, int unitPrice) => new() { ItemId = (ushort)item, UnitPrice = unitPrice };

    /// <summary>Records committed batches instead of sending them; queued replies stand in for the server.</summary>
    internal sealed class RecordingTraderSession : ITraderSession
    {
        public sealed record Batch(bool Sell, ulong Trader, long Epoch, TradeBasketLine[] Lines, long ExpectedGold);

        public List<Batch> Sent { get; } = [];

        public Queue<TradeBatchReply> Replies { get; } = new();

        public TraderView? ActiveTrader => View();

        public bool TryOpen(ulong traderNetworkId) => true;

        public bool TrySellBatch(ulong traderNetworkId, ReadOnlySpan<TradeBasketLine> lines, long expectedGold)
        {
            this.Sent.Add(new Batch(true, traderNetworkId, 0, lines.ToArray(), expectedGold));
            return true;
        }

        public bool TryBuyBatch(ulong traderNetworkId, long epoch, ReadOnlySpan<TradeBasketLine> lines, long expectedGold)
        {
            this.Sent.Add(new Batch(false, traderNetworkId, epoch, lines.ToArray(), expectedGold));
            return true;
        }

        public bool TryTakeBatchReply(out TradeBatchReply reply) => this.Replies.TryDequeue(out reply);

        public void Close()
        {
        }
    }
}
