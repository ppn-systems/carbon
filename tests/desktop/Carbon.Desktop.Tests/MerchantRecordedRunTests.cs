// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Hud.Trade;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// A run through the merchant's window: sale, cart, a new stock, each question and each answer. Written down step by step
/// are what is sent and said, and what the basket holds.
/// </summary>
public sealed class MerchantRecordedRunTests
{
    private static readonly string[] s_expected =
    [
        "open: [sale =0 | cart =0]",
        "stock 0: [sale =0 | cart 0:7x1@10=10]",
        "shift stock 0: [sale =0 | cart 0:7x6@10=60]",
        "plus 0: [sale =0 | cart 0:7x7@10=70]",
        "minus 0: [sale =0 | cart 0:7x6@10=60]",
        "shift plus 1: [sale =0 | cart 0:7x6@10 1:20x2@500=1060]",
        "buy, too little: says 'Not enough gold for the cart'",
        "buy: Buy(epoch 1: 0:7x6 1:20x2 for 1060); [sale =0 | cart 0:7x6@10 1:20x2@500=1060 waits]",
        "buy while waiting: ",
        "stock while waiting: ",
        "clear while waiting: ",
        "prices moved: [sale =0 | cart 0:7x6@10 1:20x2@500=1060 moved]",
        "buy asks: [sale =0 | cart 0:7x6@10 1:20x2@500=1060]",
        "second half of a double click: ",
        "buy again: Buy(epoch 1: 0:7x6 1:20x2 for 1060); [sale =0 | cart 0:7x6@10 1:20x2@500=1060 waits]",
        "sold out: [sale =0 | cart 0:7x6@10 1:20x2@500=1060]",
        "buy once more: Buy(epoch 1: 0:7x6 1:20x2 for 1060); [sale =0 | cart 0:7x6@10 1:20x2@500=1060 waits]",
        "bought: [sale =0 | cart =0]",
        "buy an empty cart: ",
        "tap bag: [sale 10:7x1@3+0=3 | cart =0]",
        "shift tap bag: [sale 10:7x20@3+0=60 | cart =0]",
        "minus: [sale 10:7x19@3+0=57 | cart =0]",
        "shift minus: [sale 10:7x9@3+0=27 | cart =0]",
        "plus: [sale 10:7x10@3+0=30 | cart =0]",
        "drag the favourite: [sale 10:7x10@3+0 11:8x5@4+0=50 favourite | cart =0]",
        "sell asks of the favourite: [sale 10:7x10@3+0 11:8x5@4+0=50 | cart =0]",
        "second half of a double click: ",
        "sell: Sell( 10:7x10 11:8x5 for 50); [sale 10:7x10@3+0 11:8x5@4+0=50 waits | cart =0]",
        "sell while waiting: ",
        "tap while waiting: ",
        "bag changed: [sale 10:7x10@3+0 11:8x5@4+0=50 | cart =0]",
        "tap the forged piece: [sale 10:7x10@3+0 11:8x5@4+0 12:9x1@100+2=150 forged favourite | cart =0]",
        "sell asks of both: [sale 10:7x10@3+0 11:8x5@4+0 12:9x1@100+2=150 | cart =0]",
        "sell both: Sell( 10:7x10 11:8x5 12:9x1 for 150); [sale 10:7x10@3+0 11:8x5@4+0 12:9x1@100+2=150 waits | cart =0]",
        "sold: [sale =0 | cart =0]",
        "tap the forged piece again: [sale 12:9x1@100+2=100 forged | cart =0]",
        "sell asks of the forged: [sale 12:9x1@100+2=100 | cart =0]",
        "forged further while staged: [sale 12:9x1@100+3=100 forged | cart =0]",
        "sell asks anew: [sale 12:9x1@100+3=100 | cart =0]",
        "clear the sale: [sale =0 | cart =0]",
        "stage a sale: [sale 10:7x20@3+0=60 | cart =0]",
        "stage a cart: [sale 10:7x20@3+0=60 | cart 0:7x5@10=50]",
        "and the second: [sale 10:7x20@3+0=60 | cart 0:7x5@10 1:20x2@500=1050]",
        "the same stock again: ",
        "prices and stock moved: [sale 10:7x20@2+0=40 moved | cart 0:7x4@12=48 moved]",
        "buy asks: [sale 10:7x20@2+0=40 moved | cart 0:7x4@12=48]",
        "sell asks: [sale 10:7x20@2+0=40 | cart 0:7x4@12=48]",
        "restocked: [sale 10:7x20@2+0=40 | cart 0:7x4@12=48 moved]",
        "the bag holds less: [sale 10:7x4@2+0=8 | cart 0:7x4@12=48 moved]",
        "no longer bought: [sale =0 moved | cart 0:7x4@12=48 moved]",
        "bought again: ",
        "raw materials: added 1; [sale 10:7x4@2+0=8 moved | cart 0:7x4@12=48 moved]",
        "raw materials again: added 0",
        "stock: [sale 10:7x4@2+0=8 moved | cart 0:7x5@12=60 moved]",
        "clear the cart: [sale 10:7x4@2+0=8 moved | cart =0]",
        "stock: [sale 10:7x4@2+0=8 moved | cart 0:7x1@12=12]",
        "the window closes: [sale =0 | cart =0]",
        "None: Trade failed | Trade failed",
        "InvalidRequest: Trade failed | Trade failed",
        "DuplicateLine: Trade failed | Trade failed",
        "BagChanged: Your bag changed: check the basket | Your bag changed: check the basket",
        "NotSellable: The trader does not buy something in the basket | The trader does not buy something in the basket",
        "PricesChanged: Prices changed: check the total and confirm again | Prices changed: check the total and confirm again",
        "SoldOut: The trader has fewer left than the cart asks for | The trader has fewer left than the cart asks for",
        "NotEnoughGold: Not enough gold for the cart | Not enough diamonds for the cart",
        "BagFull: Your bag cannot hold the cart | Your bag cannot hold the cart",
        "WalletFull: Your purse cannot hold that much gold | Your purse cannot hold that much gold",
        "far: Too far from the trader",
    ];

    private readonly ManualClock _clock = new();
    private readonly FakeTraders _traders;
    private readonly List<string> _calls = [];
    private readonly List<string> _record = [];
    private readonly ItemSlot[] _bag = new ItemSlot[40];
    private readonly TradeBasket _basket = new(static item => item == 8);
    private readonly TradeWindowController _window;
    private TraderView _trader = Stock(1L, [10, 500], [9, 2], [3, 4, 100]);
    private long _gold = 20L;
    private string _shown = string.Empty;

    public MerchantRecordedRunTests()
    {
        _traders = new FakeTraders(_calls);
        _window = new TradeWindowController(_basket, _clock);
        _bag[10] = new ItemSlot(7, 20);
        _bag[11] = new ItemSlot(8, 5);
        _bag[12] = new ItemSlot(9, 1, UpgradeLevel: 2);
    }

    [Fact]
    public void TheRun_SendsSaysAndHoldsWhatItAlwaysDid()
    {
        this.Frame("open");
        this.TheCart();
        this.TheSale();
        this.ANewStock();
        this.RawMaterialsAndClearing();
        this.TheTextsOfARefusal();

        _record.Should().Equal(s_expected);
    }

    private void TheCart()
    {
        this.Press("stock 0", TradeWindowTarget.Stock, 0);
        this.Press("shift stock 0", TradeWindowTarget.Stock, 0, shift: true);
        this.Press("plus 0", TradeWindowTarget.BuyPlus, 0);
        this.Press("minus 0", TradeWindowTarget.BuyMinus, 0);
        this.Press("shift plus 1", TradeWindowTarget.BuyPlus, 1, shift: true);
        this.Press("buy, too little", TradeWindowTarget.BuyButton);
        _gold = 10_000L;
        this.Press("buy", TradeWindowTarget.BuyButton);
        this.Press("buy while waiting", TradeWindowTarget.BuyButton);
        this.Press("stock while waiting", TradeWindowTarget.Stock, 0);
        this.Press("clear while waiting", TradeWindowTarget.ClearBuy);
        this.Answer("prices moved", TradeBatchKind.Buy, TradeBatchError.PricesChanged);
        this.Press("buy asks", TradeWindowTarget.BuyButton);
        this.Press("second half of a double click", TradeWindowTarget.BuyButton);
        _clock.Now += TimeSpan.FromSeconds(1);
        this.Press("buy again", TradeWindowTarget.BuyButton);
        this.Answer("sold out", TradeBatchKind.Buy, TradeBatchError.SoldOut);
        this.Press("buy once more", TradeWindowTarget.BuyButton);
        this.Answer("bought", TradeBatchKind.Buy, TradeBatchError.None);
        this.Press("buy an empty cart", TradeWindowTarget.BuyButton);
    }

    private void TheSale()
    {
        this.Tap("tap bag", 10);
        this.Tap("shift tap bag", 10, shift: true);
        this.Press("minus", TradeWindowTarget.SellMinus, 0);
        this.Press("shift minus", TradeWindowTarget.SellMinus, 0, shift: true);
        this.Press("plus", TradeWindowTarget.SellPlus, 0);
        this.Drag("drag the favourite", 11);
        this.Press("sell asks of the favourite", TradeWindowTarget.SellButton);
        this.Press("second half of a double click", TradeWindowTarget.SellButton);
        _clock.Now += TimeSpan.FromSeconds(1);
        this.Press("sell", TradeWindowTarget.SellButton);
        this.Press("sell while waiting", TradeWindowTarget.SellButton);
        this.Tap("tap while waiting", 10);
        this.Answer("bag changed", TradeBatchKind.Sell, TradeBatchError.BagChanged);
        this.Tap("tap the forged piece", 12);
        this.Press("sell asks of both", TradeWindowTarget.SellButton);
        _clock.Now += TimeSpan.FromSeconds(1);
        this.Press("sell both", TradeWindowTarget.SellButton);
        this.Answer("sold", TradeBatchKind.Sell, TradeBatchError.None);
        this.Tap("tap the forged piece again", 12);
        this.Press("sell asks of the forged", TradeWindowTarget.SellButton);
        _clock.Now += TimeSpan.FromSeconds(1);
        _bag[12] = _bag[12] with { UpgradeLevel = 3 };
        this.Frame("forged further while staged");
        this.Press("sell asks anew", TradeWindowTarget.SellButton);
        this.Press("clear the sale", TradeWindowTarget.ClearSell);
    }

    private void ANewStock()
    {
        this.Tap("stage a sale", 10, shift: true);
        this.Press("stage a cart", TradeWindowTarget.Stock, 0, shift: true);
        this.Press("and the second", TradeWindowTarget.Stock, 1, shift: true);
        _trader = Stock(1L, [10, 500], [9, 2], [3, 4, 100]);
        this.Frame("the same stock again");
        _trader = Stock(1L, [12, 500], [4, 0], [2, 4, 100]);
        this.Frame("prices and stock moved");
        this.Press("buy asks", TradeWindowTarget.BuyButton);
        _clock.Now += TimeSpan.FromSeconds(1);
        this.Press("sell asks", TradeWindowTarget.SellButton);
        _clock.Now += TimeSpan.FromSeconds(1);
        _trader = Stock(2L, [12, 500], [9, 2], [2, 4, 100]);
        this.Frame("restocked");
        _bag[10] = new ItemSlot(7, 4);
        this.Frame("the bag holds less");
        _trader = Stock(2L, [12, 500], [9, 2], [0, 4, 100]);
        this.Frame("no longer bought");
    }

    private void RawMaterialsAndClearing()
    {
        ItemRules rules = new SyncedItemCatalog().Rules;
        _trader = Stock(3L, [12, 500], [9, 2], [2, 4, 100]);
        this.Frame("bought again");
        _calls.Add($"added {_basket.Sale.AddRawMaterials(_bag, _trader, rules)}");
        this.Frame("raw materials");
        _calls.Add($"added {_basket.Sale.AddRawMaterials(_bag, _trader, rules)}");
        this.Frame("raw materials again");
        this.Press("stock", TradeWindowTarget.Stock, 0);
        this.Press("clear the cart", TradeWindowTarget.ClearBuy);
        this.Press("stock", TradeWindowTarget.Stock, 0);
        _window.Sync(null, _bag, _traders);
        this.Write("the window closes");
    }

    private void TheTextsOfARefusal()
    {
        foreach (TradeBatchError error in Enum.GetValues<TradeBatchError>())
        {
            TradeBatchReply reply = new(1UL, TradeBatchKind.Sell, OpStatus.Invalid, error, 0);
            _record.Add($"{error}: {TradeRefusalTexts.Failure(reply, usesDiamonds: false)} | {TradeRefusalTexts.Failure(reply, usesDiamonds: true)}");
        }

        TradeBatchReply far = new(1UL, TradeBatchKind.Sell, OpStatus.OutOfRange, TradeBatchError.None, 0);
        _record.Add($"far: {TradeRefusalTexts.Failure(far, usesDiamonds: false)}");
    }

    private static TraderView Stock(long epoch, int[] prices, ushort[] left, int[] sells) =>
        new(1UL, TraderKind.General, epoch, DateTimeOffset.MaxValue, [7, 20], prices, [9, 2], left, [7, 8, 9], sells, false);

    private void Frame(string name)
    {
        _window.Sync(_trader, _bag, _traders);
        this.Write(name);
    }

    private void Press(string name, TradeWindowTarget target, int index = -1, bool shift = false)
    {
        this.Mouse(new TradeWindowHit(target, index), pressed: true, down: true, shift, Vector2.Zero);
        this.Mouse(new TradeWindowHit(target, index), pressed: false, down: false, shift, Vector2.Zero);
        this.Frame(name);
    }

    private void Tap(string name, int slot, bool shift = false) => this.Press(name, TradeWindowTarget.Bag, slot, shift);

    private void Drag(string name, int slot)
    {
        this.Mouse(new TradeWindowHit(TradeWindowTarget.Bag, slot), pressed: true, down: true, shift: false, Vector2.Zero);
        this.Mouse(new TradeWindowHit(TradeWindowTarget.SellArea), pressed: false, down: true, shift: false, new Vector2(40f, 0f));
        this.Mouse(new TradeWindowHit(TradeWindowTarget.SellArea), pressed: false, down: false, shift: false, new Vector2(40f, 0f));
        this.Frame(name);
    }

    private void Mouse(TradeWindowHit hit, bool pressed, bool down, bool shift, Vector2 at)
    {
        if (_window.Handle(hit, pressed, down, shift, at, _bag, _trader, _gold, _traders) is { } toast)
        {
            _calls.Add($"says '{toast}'");
        }
    }

    private void Answer(string name, TradeBatchKind kind, TradeBatchError error)
    {
        _traders.Replies.Enqueue(new TradeBatchReply(1UL, kind, error == TradeBatchError.None ? OpStatus.Ok : OpStatus.Conflict, error, 0));
        this.Frame(name);
    }

    private void Write(string name)
    {
        List<string> parts = [.. _calls];
        _calls.Clear();
        string held = this.Held();
        if (held != _shown)
        {
            parts.Add(held);
            _shown = held;
        }

        _record.Add($"{name}: {string.Join("; ", parts)}");
    }

    private string Held()
    {
        string sale = string.Join(' ', _basket.Sale.Lines.Select(static l => $"{l.Slot}:{l.ItemId}x{l.Quantity}@{l.UnitPrice}+{l.UpgradeLevel}"));
        string cart = string.Join(' ', _basket.Cart.Lines.Select(static l => $"{l.Slot}:{l.ItemId}x{l.Quantity}@{l.UnitPrice}"));
        string saleFlags = Flags(
            (_basket.Sale.IsPending, "waits"), (_basket.Sale.PricesChanged, "moved"),
            (_basket.Sale.Warnings.NeedsEnhancedConfirm, "forged"), (_basket.Sale.Warnings.NeedsFavoriteConfirm, "favourite"));
        string cartFlags = Flags((_basket.Cart.IsPending, "waits"), (_basket.Cart.PricesChanged, "moved"));
        return $"[sale {sale}={_basket.Sale.Total}{saleFlags} | cart {cart}={_basket.Cart.Total}{cartFlags}]";
    }

    private static string Flags(params ReadOnlySpan<(bool On, string Name)> flags)
    {
        string text = string.Empty;
        foreach ((bool on, string name) in flags)
        {
            if (on)
            {
                text += " " + name;
            }
        }

        return text;
    }

    private sealed class FakeTraders(List<string> calls) : ITraderSession
    {
        public Queue<TradeBatchReply> Replies { get; } = new();

        public TraderView? ActiveTrader => null;

        public bool TryOpen(ulong traderNetworkId) => false;

        public bool TrySellBatch(ulong traderNetworkId, ReadOnlySpan<TradeBasketLine> lines, long expectedGold)
        {
            calls.Add($"Sell({Describe(lines)} for {expectedGold})");
            return true;
        }

        public bool TryBuyBatch(ulong traderNetworkId, long epoch, ReadOnlySpan<TradeBasketLine> lines, long expectedGold)
        {
            calls.Add($"Buy(epoch {epoch}:{Describe(lines)} for {expectedGold})");
            return true;
        }

        public bool TryTakeBatchReply(out TradeBatchReply reply) => this.Replies.TryDequeue(out reply);

        public void Close()
        {
        }

        private static string Describe(ReadOnlySpan<TradeBasketLine> lines)
        {
            string text = string.Empty;
            foreach (TradeBasketLine line in lines)
            {
                text += $" {line.Slot}:{line.ItemId}x{line.Quantity}";
            }

            return text;
        }
    }
}
