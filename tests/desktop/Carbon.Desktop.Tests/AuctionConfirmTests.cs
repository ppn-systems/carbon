// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Gameplay.Auction;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Auction;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Desktop.Ui.Skin;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Testing;
using NSubstitute;
using FluentAssertions;
using Carbon.Desktop.Abstractions.World;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Auction clicks: cancelling asks once, and a listing the player cannot pay for is not sent.</summary>
public sealed class AuctionConfirmTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly SubstituteWorldSession _session = new();
    private readonly HudUiState _state = new();
    private readonly AuctionInteraction _interaction;
    private readonly ManualClock _clock = new();
    private readonly HudOverlayRenderer _hud;

    public AuctionConfirmTests()
    {
        _session.Inner.Items.Returns(new SyncedItemCatalog());
        _session.Inner.LocalPlayerGold.Returns(100L);
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state, uiSettings: new UiSettings());
        _interaction = new AuctionInteraction(_session, _hud, _clock);
    }

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void Cancel_FirstClickAsks_SecondSends()
    {
        _state.Auction = Contents(mine: [new AuctionEntry(7UL, 50L, 60, "Me", true, ItemSlot.Empty)]);
        _state.AuctionView.Tab = AuctionTab.Mine;
        AuctionLayout layout = AuctionLayout.For(Width, Height);

        this.Click(layout.Cancel(0));
        _session.Inner.Auction.DidNotReceiveWithAnyArgs().TryCancel(default);
        _clock.Advance(TimeSpan.FromSeconds(1.0));
        this.Click(layout.Cancel(0));

        _session.Inner.Auction.Received(1).TryCancel(7UL);
    }

    [Fact]
    public void Buy_MoreGoldThanThePlayerHas_AsksNothingAndSendsNothing()
    {
        _state.Auction = Contents(found: [new AuctionEntry(9UL, 101L, 60, "Ann", false, ItemSlot.Empty)]);
        AuctionLayout layout = AuctionLayout.For(Width, Height);

        this.Click(layout.Buy(0));
        this.Click(layout.Buy(0));

        Assert.Equal(0UL, _state.AuctionView.ConfirmBuy);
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

        panel.Read(new SyncedItemCatalog().Rules, null, in layout, contents, view, bag);

        panel.ReasonKey.Should().Be(reason);
        RectangleF sell = layout.Sell;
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
        _state.Auction = new AuctionContents(new AuctionTerms(5, 2, 1L, 1L, 100_000_000L, 10), 0, 0, [], [], []);
        _state.AuctionView.Tab = AuctionTab.Mine;
        _state.AuctionView.SellSlot = slot;
        _state.AuctionView.Price.SetText(price);
        RectangleF sell = AuctionLayout.For(Width, Height).Sell;

        this.Click(sell);
        _clock.Advance(TimeSpan.FromSeconds(1.0));
        this.Click(sell);

        _session.Inner.Auction.DidNotReceiveWithAnyArgs().TryCreate(default, default, default, default);
        _state.AuctionView.ConfirmSell.Should().BeFalse();
    }

    [Fact]
    public void AGoldClaim_ReadsItsAmountAsEveryOtherWindowDoes()
    {
        AuctionViewState view = new();

        view.Labels.Refresh(
            new AuctionContents(default, 0, 0, [], [], [new AuctionEntry(1UL, 49_985L, 0, "", false, ItemSlot.Empty)]),
            view, Substitute.For<IWorldInventoryView>(), ItemSlot.Empty, font: null);

        view.Labels.Claims[0].Item.Should().Contain("49,985");
    }

    private static AuctionContents Contents(AuctionEntry[]? found = null, AuctionEntry[]? mine = null) =>
        new(default, 0, found?.Length ?? 0, found ?? [], mine ?? [], []);

    private void Click(RectangleF rect) => _interaction.HandleWindowInput(
        default(DesktopInputFrame) with
        {
            MouseScreenPosition = new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f)),
            LeftClickPressed = true,
        },
        Width,
        Height);
}
