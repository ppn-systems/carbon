// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Economy.Auction;
using Carbon.Desktop.Hud.Economy.Auction.Selling;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Auction clicks: cancelling asks once, and a listing the player cannot pay for is not sent.</summary>
public sealed class AuctionConfirmTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly SubstituteWorldSession _session = new();
    private readonly HudUiState _state = new();
    private readonly ManualClock _clock = new();
    private readonly HudOverlayRenderer _hud;

    public AuctionConfirmTests()
    {
        _session.Inner.Items.Returns(new SyncedItemCatalog());
        _session.Inner.LocalPlayerGold.Returns(100L);
        _hud = new HudOverlayRenderer(_session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), _state, time: _clock);
    }

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void Cancel_FirstClickAsks_SecondSends()
    {
        _hud.AuctionWindow.Show(Contents(mine: [new AuctionEntry(7UL, 50L, 60, "Me", true, ItemSlot.Empty)]));
        _hud.AuctionWindow.View.Tab = AuctionTab.Mine;
        AuctionLayout layout = AuctionLayout.For(Width, Height);

        this.Click(layout.Mine(0));
        this.Click(layout.PaneButton);
        _session.Inner.Auction.DidNotReceiveWithAnyArgs().TryCancel(default);
        _clock.Advance(TimeSpan.FromSeconds(1.0));
        this.Click(layout.PaneButton);

        _session.Inner.Auction.Received(1).TryCancel(7UL);
    }

    [Fact]
    public void Buy_MoreGoldThanThePlayerHas_AsksNothingAndSendsNothing()
    {
        _hud.AuctionWindow.Show(Contents(found: [new AuctionEntry(9UL, 101L, 60, "Ann", false, ItemSlot.Empty)]));
        AuctionLayout layout = AuctionLayout.For(Width, Height);

        this.Click(layout.PaneButton);
        this.Click(layout.PaneButton);

        Assert.Equal(0UL, _hud.AuctionWindow.View.ConfirmBuy);
        _session.Inner.Auction.DidNotReceiveWithAnyArgs().TryBuy(default, default);
    }

    [Theory]
    [InlineData(-1, "40", "auction.sell.need_item")]
    [InlineData(0, "", "auction.sell.need_price")]
    [InlineData(0, "999999999", "auction.error.price_out_of_range")]
    [InlineData(0, "40", null)]
    public void SaleCard_DisablesTheButtonAndSaysWhy(int slot, string price, string? reason)
    {
        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        bag[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        AuctionViewState view = new() { SellSlot = slot };
        view.Price.SetText(price);
        AuctionContents contents = new(new AuctionTerms(5, 2, 1L, 1L, 100_000_000L, 10), 0, 0, [], [], []);
        AuctionLayout layout = AuctionLayout.For(Width, Height);
        AuctionSalePanel panel = new();

        panel.Read(contents, view, bag);

        panel.ReasonKey.Should().Be(reason);
        RectangleF sell = layout.PaneButton;
        panel.SellState(sell.Center, in sell, pointerDown: false)
            .Should().Be(reason is null ? UiButtonState.Hover : UiButtonState.Disabled);
    }

    [Theory]
    [InlineData(-1, "40")]
    [InlineData(0, "")]
    [InlineData(0, "999999999")]
    public void Sell_WithoutAnItemOrAPriceTheHouseTakes_IsDisabled(int slot, string price)
    {
        _session.Inventory[0] = new ItemSlot(4U, 3);
        _hud.AuctionWindow.Show(new AuctionContents(new AuctionTerms(5, 2, 1L, 1L, 100_000_000L, 10), 0, 0, [], [], []));
        _hud.AuctionWindow.View.Tab = AuctionTab.Mine;
        _hud.AuctionWindow.View.SellSlot = slot;
        _hud.AuctionWindow.View.Price.SetText(price);
        RectangleF sell = AuctionLayout.For(Width, Height).PaneButton;

        this.Click(sell);
        _clock.Advance(TimeSpan.FromSeconds(1.0));
        this.Click(sell);

        _session.Inner.Auction.DidNotReceiveWithAnyArgs().TryCreate(default, default, default, default);
        _hud.AuctionWindow.View.ConfirmSell.Should().BeFalse();
    }

    [Fact]
    public void AGoldClaim_ReadsItsAmountAsEveryOtherWindowDoes()
    {
        AuctionViewState view = new();

        view.Labels.Refresh(
            new AuctionContents(default, 0, 0, [], [], [new AuctionEntry(1UL, 49_985L, 0, "", false, ItemSlot.Empty)]),
            view, Substitute.For<IWorldInventoryView>());

        view.Labels.Claims[0].Title.Should().Contain("49,985");
    }

    private static AuctionContents Contents(AuctionEntry[]? found = null, AuctionEntry[]? mine = null) =>
        new(default, 0, found?.Length ?? 0, found ?? [], mine ?? [], []);

    private void Deliver(DesktopInputFrame input, int width, int height) => _hud.Input.DeliverInput(_session, WindowFrames.Of(in input, width, height));

    private void Click(RectangleF rect) => this.Deliver(
        default(DesktopInputFrame) with
        {
            MouseScreenPosition = new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f)),
            LeftClickPressed = true,
        },
        Width,
        Height);
}
