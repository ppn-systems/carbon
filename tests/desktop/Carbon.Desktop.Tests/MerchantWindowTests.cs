// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud.Trade;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The trader window: every good and every offered stack can be reached, and a side tells what stands in its way.</summary>
[Collection("GameText")]
public sealed class MerchantWindowTests
{
    private const uint Pelt = 102U;

    private static TraderView Goods(int count, int left = 3, int price = 5) => new(
        1UL, TraderKind.Merchant, 1L, DateTimeOffset.MaxValue,
        [.. Enumerable.Range(1, count).Select(static id => (ushort)id)],
        [.. Enumerable.Repeat(price, count)],
        [.. Enumerable.Repeat((ushort)left, count)],
        [.. Enumerable.Repeat((ushort)left, count)],
        [(ushort)Pelt], [2], CanRepair: false);

    [Fact]
    public void SixteenGoodsAndThirtySixSaleLines_AreAllReached()
    {
        TradeBasket basket = new();
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            basket.AddFromBag(i, new ItemSlot(Pelt, 1), Goods(16), wholeStack: true).Should().BeTrue();
        }

        TradeScrollBars bars = new();
        TradeModalLayout layout = TradeModalLayout.For(1280, 720, 16, 0, basket.SellLines.Count, 0);
        Vector2 goodsEnd = Centre(TradeScrollBars.BottomEnd(layout.GoodsTrack));
        Vector2 saleEnd = Centre(TradeScrollBars.BottomEnd(layout.SaleTrack));

        bars.HandlePointer(in layout, goodsEnd, pressed: true, down: true, out int firstStock, out _).Should().BeTrue();
        firstStock.Should().Be(TradeModalLayout.MaxStockRows);
        bars.HandlePointer(in layout, saleEnd, pressed: true, down: true, out _, out int firstSale).Should().BeTrue();
        firstSale.Should().Be(TradeModalLayout.MaxSaleRows);

        basket.ScrollSell(100, TradeModalLayout.MaxSaleRows);
        basket.SellScroll.Should().Be(31, "the last five of 36 are shown");
    }

    [Fact]
    public async System.Threading.Tasks.Task PlusOfARow_StopsAtWhatTheTraderHasLeft()
    {
        TraderView trader = Goods(2, left: 3);
        TradeBasket basket = new();
        TradeModalLayout layout = TradeModalLayout.For(1280, 720, 2, 0);
        RectangleF row = layout.StockRow(1);
        RectangleF stepper = TradeModalLayout.StockStepper(in row);
        Vector2 plus = Centre(UiStepper.PlusRect(in stepper, hasMax: false));
        RecordingWorldSession world = new();
        try
        {
            TradeWindowHit hit = TradeModalWidget.HitTest(plus, trader, basket, world, 1280, 720);

            hit.Should().Be(new TradeWindowHit(TradeWindowTarget.BuyPlus, 1));
            basket.AddFromStock(hit.Index, trader, 10).Should().BeTrue();
            basket.AddFromStock(hit.Index, trader, 1).Should().BeFalse();
            basket.InCartAt(1).Should().Be(3);
            basket.AdjustBuy(1, -3, trader).Should().BeTrue();
            basket.BuyLines.Should().BeEmpty();
        }
        finally
        {
            await world.DisposeAsync();
        }
    }

    [Fact]
    public void Footer_TellsAChangedPrice_AndAsksToConfirm()
    {
        TradeBasket basket = new();
        basket.AddFromStock(0, Goods(1, price: 5), 1).Should().BeTrue();
        TraderView dearer = Goods(1, price: 6);
        basket.Sync(dearer, new ItemSlot[PlayerInventoryLayout.TotalCapacity]);
        TradeView view = new(TradeModalLayout.For(1280, 720, 1, 0), dearer, basket, 1_000L, null, false);

        TradeSide buying = TradeSide.Buying(in view);

        buying.Notice(view.Balance).Text.Should().Be(GameText.Get("trade_basket.prices_changed"));
        buying.ActionLabel.Should().Be(GameText.Get("trade_basket.confirm"));
    }

    [Fact]
    public void Footer_WithoutTheGold_SaysSo()
    {
        TradeBasket basket = new();
        TraderView trader = Goods(1, price: 50);
        basket.AddFromStock(0, trader, 1).Should().BeTrue();
        TradeView view = new(TradeModalLayout.For(1280, 720, 1, 0), trader, basket, 49L, null, false);

        TradeSide.Buying(in view).Notice(view.Balance).Text.Should().Be(GameText.Get("trade_basket.not_enough_gold"));
    }

    [Fact]
    public void TooLittle_OfAMerchantThatTakesDiamonds_NamesDiamondsInWindowNoticeAndRefusal()
    {
        TradeBasket basket = new();
        TraderView trader = Goods(1, price: 50) with { UsesDiamonds = true };
        basket.AddFromStock(0, trader, 1).Should().BeTrue();
        TradeView view = new(TradeModalLayout.For(1280, 720, 1, 0), trader, basket, 49L, null, false);
        string diamonds = GameText.Get("trade_basket.not_enough_diamonds");

        TradeSide.Buying(in view).Notice(view.Balance).Text.Should().Be(diamonds);
        TradeBasket.DescribeTooLittle(trader.UsesDiamonds).Should().Be(diamonds);
        TradeBatchReply refused = new(trader.TraderNetworkId, TradeBatchKind.Buy, OpStatus.Invalid, TradeBatchError.NotEnoughGold, 0);
        TradeBasket.DescribeFailure(refused, trader.UsesDiamonds).Should().Be(diamonds).And.NotBe(GameText.Get("trade_basket.not_enough_gold"));
    }

    private static Vector2 Centre(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
}
