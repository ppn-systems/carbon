// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Gameplay.Treasure;
using Carbon.Desktop.Hud.Activities.Treasure;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Economy.Auction;
using Carbon.Desktop.Hud.Economy.Storage;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Social.Mail;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Whatever cannot be undone asks first: a double click does not act, and an answer counts only for what was asked.
/// The party, bounty and leave-run buttons have the same checks beside their own tests.
/// </summary>
public sealed class ConfirmationTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const ulong Trader = 5UL;

    private readonly SubstituteWorldSession _session = new();
    private readonly ISocialSession _social = Substitute.For<ISocialSession>();
    private readonly HudUiState _state = new();
    private readonly ManualClock _clock = new();
    private readonly HudOverlayRenderer _hud;

    public ConfirmationTests()
    {
        _session.Inner.Items.Returns(new SyncedItemCatalog());
        _session.Inner.LocalPlayerGold.Returns(100_000L);
        _session.Social = _social;
        _hud = new HudOverlayRenderer(_session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), _state, time: _clock);
    }

    private void Deliver(DesktopInputFrame input) => _hud.Input.DeliverInput(_session, WindowFrames.Of(in input, Width, Height));

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void AuctionBuyCancelAndSell_DoubleClick_DoNotAct()
    {
        _session.Inventory[0] = new ItemSlot(4U, 3);
        _hud.AuctionWindow.Show(new AuctionContents(
            new AuctionTerms(5, 2, 1L, 1L, 100_000_000L, 10), 0, 1,
            [new AuctionEntry(9UL, 50L, 60, "Ann", false, ItemSlot.Empty)],
            [new AuctionEntry(7UL, 50L, 60, "Me", true, ItemSlot.Empty)], []));
        AuctionLayout layout = AuctionLayout.For(Width, Height);
        void Click(RectangleF rect) => this.Deliver(At(rect));

        this.DoubleClick(() => Click(layout.PaneButton));
        _hud.AuctionWindow.View.Tab = AuctionTab.Mine;
        Click(layout.Mine(0));
        this.DoubleClick(() => Click(layout.PaneButton));
        _hud.AuctionWindow.View.ChosenOwn = 0UL;
        _hud.AuctionWindow.View.SellSlot = 0;
        _hud.AuctionWindow.View.Price.SetText("40");
        this.DoubleClick(() => Click(layout.PaneButton));

        _session.Inner.Auction.DidNotReceiveWithAnyArgs().TryBuy(default, default);
        _session.Inner.Auction.DidNotReceiveWithAnyArgs().TryCancel(default);
        _session.Inner.Auction.DidNotReceiveWithAnyArgs().TryCreate(default, default, default, default);

        _clock.Advance(TimeSpan.FromSeconds(1.0));
        Click(layout.PaneButton);
        _session.Inner.Auction.Received(1).TryCreate(0, 4, 3, 40L);
    }

    [Fact]
    public void AuctionSell_AChangedPrice_AsksAgain()
    {
        _session.Inventory[0] = new ItemSlot(4U, 3);
        _hud.AuctionWindow.Show(new AuctionContents(new AuctionTerms(5, 2, 1L, 1L, 100_000_000L, 10), 0, 0, [], [], []));
        _hud.AuctionWindow.View.Tab = AuctionTab.Mine;
        _hud.AuctionWindow.View.SellSlot = 0;
        AuctionLayout layout = AuctionLayout.For(Width, Height);
        _hud.AuctionWindow.View.Price.SetText("40");

        this.Deliver(At(layout.PaneButton));
        _clock.Advance(TimeSpan.FromSeconds(1.0));
        _hud.AuctionWindow.View.Price.SetText("400");
        this.Deliver(At(layout.PaneButton));

        _session.Inner.Auction.DidNotReceiveWithAnyArgs().TryCreate(default, default, default, default);
        _hud.AuctionWindow.View.ConfirmSell.Should().BeTrue();
    }

    [Fact]
    public void SendMail_DoubleClick_DoesNotSend_AndAChangedLetterAsksAgain()
    {
        _hud.MailWindow.Show(new MailContents(0, 0, [], 20L, 30L, 2, 100_000L));
        _hud.MailWindow.View.Tab = MailTab.Write;
        _hud.MailWindow.View.Recipient.SetText("Ann");
        _hud.MailWindow.View.Gold.SetText("10");
        MailLayout layout = MailLayout.For(Width, Height);
        void Click() => this.Deliver(At(layout.Send));

        this.DoubleClick(Click);
        _hud.MailWindow.View.Gold.SetText("1000");
        _clock.Advance(TimeSpan.FromSeconds(1.0));
        Click();

        _session.Inner.Mail.DidNotReceiveWithAnyArgs().TrySend(default!);
        _clock.Advance(TimeSpan.FromSeconds(1.0));
        Click();
        _ = _session.Inner.Mail.ReceivedWithAnyArgs(1).TrySend(default!);
    }

    [Fact]
    public void MailClaim_ASecondPressAfterTheAnswer_DeletesNothing()
    {
        _hud.MailWindow.Show(Letter(gold: 50L));
        _hud.MailWindow.View.Selected = 3UL;
        MailLayout layout = MailLayout.For(Width, Height);
        DesktopInputFrame press = At(layout.Claim);

        this.Deliver(press);
        _hud.MailWindow.Show(Letter(gold: 0L));
        this.Deliver(press);

        _ = _session.Inner.Mail.Received(1).TryClaim(3UL);
        _ = _session.Inner.Mail.DidNotReceiveWithAnyArgs().TryDelete(default);
        this.Deliver(At(layout.Delete));
        _ = _session.Inner.Mail.Received(1).TryDelete(3UL);
    }

    [Fact]
    public void GuildDonation_DoubleClick_DoesNotDonate_AndALevelGainedAsksAgain()
    {
        _hud.GuildVaultWindow.Show(Vault(next: 35_000L));
        GuildVaultLayout layout = GuildVaultLayout.For(Width, Height);
        // The next level's button asks; Confirm, across the first two places, answers.
        void Click() => this.Deliver(At(_hud.GuildVaultWindow.View.ConfirmDonate < 0 ? layout.Donate(2) : layout.Confirm));

        this.DoubleClick(Click);
        _hud.GuildVaultWindow.Show(Vault(next: 90_000L));
        _clock.Advance(TimeSpan.FromSeconds(1.0));
        Click();

        _ = _social.Vault.DidNotReceiveWithAnyArgs().TryDonate(default);
        _clock.Advance(TimeSpan.FromSeconds(1.0));
        Click();
        _ = _social.Vault.Received(1).TryDonate(80_000L);
    }

    [Fact]
    public void TreasureGiveUp_DoubleClick_DoesNotGiveUp_AndAnotherHuntAsksAgain()
    {
        TreasureInteraction treasure = new();
        TreasureView hunt = new(default, 1, 10, 10, 20);
        TreasureView other = new(default, 2, 90, 90, 20);
        Vector2 button = TreasureTrackerWidget.GiveUpRect(Width, 0f).Center;
        DateTimeOffset now = DateTimeOffset.UnixEpoch;
        int given = 0;
        bool GiveUp() => ++given > 0;
        void Click(in TreasureView view, double after) =>
            _ = treasure.HandleClick(button, Width, 0f, in view, now += TimeSpan.FromSeconds(after), () => false, GiveUp);

        Click(in hunt, 0);
        Click(in hunt, 0.1);
        Click(in other, 1);
        given.Should().Be(0);
        Click(in other, 1);
        given.Should().Be(1);
    }

    [Fact]
    public void TradeBasketEnhancedSale_DoubleClick_DoesNotSell_AndAChangedBasketAsksAgain()
    {
        TradeBasketTests.RecordingTraderSession trader = new();
        TraderView view = TraderViews.Of(Trader, TraderKind.General, 1L, default, [], [], [], [4], [5], false);
        TradeBasket basket = new();
        ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        bag[0] = new ItemSlot(4U, 3, UpgradeLevel: 2);
        basket.Sale.AddFromBag(0, bag[0], view, wholeStack: false).Should().BeTrue();

        basket.Sale.Press(trader, Trader, 10.0).Should().Be(TradeBasketStep.ConfirmEnhanced);
        basket.Sale.Press(trader, Trader, 10.1).Should().Be(TradeBasketStep.Nothing, "a double click is one press");
        basket.Sale.AddFromBag(0, bag[0], view, wholeStack: false).Should().BeTrue();
        basket.Sale.Warnings.NeedsEnhancedConfirm.Should().BeTrue("the amount changed");
        basket.Sale.Press(trader, Trader, 11.0).Should().Be(TradeBasketStep.ConfirmEnhanced);
        basket.Sale.Press(trader, Trader, 12.0).Should().Be(TradeBasketStep.Sent);
    }

    private static MailContents Letter(long gold) =>
        new(0, 1, [new MailEntry(3UL, true, false, "Ann", "hi", gold, 60, [])], 20L, 30L, 2, 100_000L);

    private static GuildVaultContents Vault(long next) =>
        new(2, 27, 10_000L, 10_000L, next, 5, new ItemSlot[54], []);

    private static DesktopInputFrame At(RectangleF rect) =>
        default(DesktopInputFrame) with { MouseScreenPosition = rect.Center, LeftClickPressed = true, LeftMouseDown = true };

    private void DoubleClick(Action click)
    {
        click();
        _clock.Advance(TimeSpan.FromSeconds(0.1));
        click();
        _clock.Advance(TimeSpan.FromSeconds(1.0));
    }
}
