// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Gameplay.Auction;
using Carbon.Desktop.Gameplay.Mail;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Desktop.Gameplay.Smelting;
using Carbon.Desktop.Gameplay.Storage;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Auction;
using Carbon.Desktop.Hud.Festivals;
using Carbon.Desktop.Hud.LuckyWheel;
using Carbon.Desktop.Hud.Mail;
using Carbon.Desktop.Hud.PlayerTrade;
using Carbon.Desktop.Hud.Smelting;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Hud.Trade;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Economy.Seasons;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// At 1920x1080 a window is drawn on a smaller canvas than the pointer moves on: a click on the drawn middle of a button of
/// every goods window reaches that button.
/// </summary>
public sealed class GoodsWindowClickTests : IDisposable
{
    private const int Width = 1920;
    private const int Height = 1080;
    private const uint Wood = 4U;

    private readonly SubstituteWorldSession _session = new();
    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;

    public GoodsWindowClickTests()
    {
        _session.Inner.Items.Returns(new SyncedItemCatalog());
        _session.Inner.LocalPlayerGold.Returns(100_000L);
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state);
        _hud.UiScale.Resize(Width, Height);
        _hud.UiScale.CanvasWidth.Should().BeLessThan(Width, "the test means nothing where canvas and window are the same");
    }

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    private int CanvasWidth => _hud.UiScale.CanvasWidth;

    private int CanvasHeight => _hud.UiScale.CanvasHeight;

    [Fact]
    public void Merchant_AllMaterials()
    {
        TraderView trader = new(1UL, TraderKind.Merchant, 1L, DateTimeOffset.MaxValue, [1], [5], [3], [3], [(ushort)Wood], [2], CanRepair: false);
        _hud.TradeWindow.Show(trader);
        _session.Inventory[PlayerInventoryLayout.HotbarCount] = new ItemSlot(Wood, 4);
        TradeInteraction interaction = new(_session, _hud, new DesktopOptions(), static (in _) => true, static () => false, static () => { });
        TradeModalLayout layout = TradeModalLayout.For(this.CanvasWidth, this.CanvasHeight, 1, 0);

        interaction.HandleWindowInput(this.Press(layout.Materials), Width, Height);

        _hud.TradeWindow.Basket.Sale.Lines.Should().NotBeEmpty();
    }

    [Fact]
    public void Chest_Close()
    {
        _hud.ChestWindow.Show(new ChestView(0, 0, 27, new ItemSlot[27]));

        new ChestInteraction(_session, _hud).HandleWindowInput(
            this.Press(ChestLayout.For(this.CanvasWidth, this.CanvasHeight, 27).Close), Width, Height);

        _hud.ChestWindow.Content.Should().BeNull();
    }

    [Fact]
    public void Furnace_Close()
    {
        _hud.FurnaceWindow.Show(new FurnaceView(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0f, 0f, false, DateTimeOffset.UnixEpoch));

        new FurnaceInteraction(_session, _hud, new DesktopOptions()).HandleWindowInput(
            this.Press(FurnaceLayout.For(this.CanvasWidth, this.CanvasHeight).Close), Width, Height);

        _hud.FurnaceWindow.Content.Should().BeNull();
    }

    [Fact]
    public void GuildVault_Donate()
    {
        _session.Social = Substitute.For<ISocialSession>();
        _hud.GuildVaultWindow.Show(new GuildVaultContents(2, 27, 10_000L, 10_000L, 35_000L, 5, new ItemSlot[54], []));

        new GuildVaultInteraction(_session, _hud).HandleWindowInput(
            this.Press(GuildVaultLayout.For(this.CanvasWidth, this.CanvasHeight).Donate(1)), Width, Height);

        _hud.GuildVaultWindow.View.ConfirmDonate.Should().Be(1);
    }

    [Fact]
    public void PlayerTrade_Cancel()
    {
        _session.Inner.PlayerTrade.Returns(Substitute.For<IPlayerTradeSession>());
        _hud.PlayerTradeWindow.Show(new PlayerTradeView(
            1U, PlayerTradePhase.Open, 2UL, "Ann", 1U, DateTimeOffset.UnixEpoch, false, false, false, false, 0L, 0L, [], []));

        new PlayerTradeInteraction(_session, _hud, new DesktopOptions()).HandleWindowInput(
            this.Press(PlayerTradeLayout.For(this.CanvasWidth, this.CanvasHeight).Button(PlayerTradeTarget.Cancel)), Width, Height);

        _hud.PlayerTradeWindow.Content.Should().BeNull();
    }

    [Fact]
    public void Auction_CancelListing()
    {
        _hud.AuctionWindow.Show(new AuctionContents(
            new AuctionTerms(5, 2, 1L, 1L, 100_000_000L, 10), 0, 1, [], [new AuctionEntry(7UL, 50L, 60, "Me", true, ItemSlot.Empty)], []));
        _hud.AuctionWindow.View.Tab = AuctionTab.Mine;

        new AuctionInteraction(_session, _hud).HandleWindowInput(
            this.Press(AuctionLayout.For(this.CanvasWidth, this.CanvasHeight).Cancel(0)), Width, Height);

        _hud.AuctionWindow.View.ConfirmCancel.Should().Be(7UL);
    }

    [Fact]
    public void Mail_Claim()
    {
        _hud.MailWindow.Show(new MailContents(0, 1, [new MailEntry(3UL, true, false, "Ann", "hi", 50L, 60, [])], 20L, 30L, 2, 100_000L));
        _hud.MailWindow.View.Selected = 3UL;

        new MailInteraction(_session, _hud).HandleWindowInput(
            this.Press(MailLayout.For(this.CanvasWidth, this.CanvasHeight).Claim), Width, Height);

        _ = _session.Inner.Mail.Received(1).TryClaim(3UL);
    }

    [Fact]
    public void FestivalShop_Buy()
    {
        _session.Season = new SeasonView(SeasonKind.Christmas, 0L, null);
        _hud.FestivalWindow.Open(7UL);
        System.Collections.Immutable.ImmutableArray<FestivalOffer> offers = FestivalCatalog.Embedded.Get(SeasonKind.Christmas)!.Offers;
        RectangleF panel = FestivalWindowLayout.Panel(this.CanvasWidth, this.CanvasHeight, Math.Min(offers.Length, FestivalWindowLayout.MaxRows));
        RectangleF row = FestivalWindowLayout.Row(in panel, 0);
        IGameplayController controller = Substitute.For<IGameplayController>();

        this.Click(controller, FestivalWindowLayout.Buy(in row));

        _session.SeasonExchanges.Should().Equal((7UL, (ushort)offers[0].ItemId, 1));
    }

    [Fact]
    public void LuckyWheel_Spin()
    {
        SyncedItemCatalog items = new();
        _session.Inner.Items.Returns(items);
        _session.Inventory[0] = new ItemSlot(items.Rules.LuckyWheel.TicketItemId, 10);
        _hud.LuckyWheelWindow.Open(_session, 3UL);
        IGameplayController controller = Substitute.For<IGameplayController>();

        this.Click(controller, LuckyWheelLayout.For(this.CanvasWidth, this.CanvasHeight).SpinOne);

        _ = _session.Inner.LuckyWheel.Received(1).TrySpin(3UL, 1);
    }

    private void Click(IGameplayController controller, RectangleF drawn) =>
        _ = _hud.Input.RouteWindowClick(
            _session, controller, Substitute.For<ITraderSession>(), Substitute.For<ISocialSession>(), this.OnScreen(drawn),
            true, Width, Height);

    // Where the middle of a rectangle drawn on the canvas is on the screen.
    private Vector2 OnScreen(RectangleF drawn) => _hud.UiScale.ToWindow(drawn.Center);

    private DesktopInputFrame Press(RectangleF drawn) =>
        default(DesktopInputFrame) with { MouseScreenPosition = this.OnScreen(drawn), LeftClickPressed = true, LeftMouseDown = true };
}
