// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Economy.Auction;
using Carbon.Desktop.Hud.Economy.Auction.Browsing;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Windows.Stations;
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

/// <summary>What the redrawn auction window shows and keeps (prompt 334).</summary>
[Collection("GameText")]
public sealed class AuctionWindowLookTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly SubstituteWorldSession _session = new();
    private readonly ManualClock _clock = new();
    private readonly HudOverlayRenderer _hud;

    public AuctionWindowLookTests()
    {
        _session.Inner.Items.Returns(new SyncedItemCatalog());
        _session.Inner.LocalPlayerGold.Returns(100_000L);
        _hud = new HudOverlayRenderer(
            Substitute.For<IGraphicsDevice>(), string.Empty, Substitute.For<IVectorArtLibrary>(), new HudUiState(),
            time: _clock);
        ItemSlot wood = new(4U, 3);
        this.Window.Show(new AuctionContents(
            new AuctionTerms(5, 2, 1L, 1L, 100_000_000L, 10), 0, 2,
            [new AuctionEntry(11UL, 50L, 600, "Ann", false, wood), new AuctionEntry(12UL, 60L, 600, "Bob", false, wood)], [], []));
    }

    private AuctionWindow Window => _hud.AuctionWindow;

    private static AuctionLayout Layout => AuctionLayout.For(Width, Height);

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void AFilter_GoesBackWithOneChoice()
    {
        this.Choose(AuctionFilter.Category, 3);
        _session.Inner.Auction.ClearReceivedCalls();

        this.Choose(AuctionFilter.Category, 0);

        _session.Inner.Auction.Received(1).TrySearch(Arg.Is<AuctionSearch>(static s => s.Category == ItemCategory.None));
        this.Window.View.Open.Should().Be(AuctionFilter.None);
    }

    [Fact]
    public void ABoughtItem_StaysOnTheStage_UntilSomethingElseIsChosen()
    {
        this.Buy(AuctionResultCode.Ok);

        this.Window.View.Done.Shown.Should().BeTrue();
        this.Window.View.Done.Gold.Should().Be(50L);
        this.Window.View.Done.Item.ItemId.Should().Be(4U);

        this.Click(Layout.Found(1));

        this.Window.View.Done.Shown.Should().BeFalse();
    }

    [Fact]
    public void AfterASaleWasPosted_AListingOnTheSearchPageCanStillBeBought()
    {
        _session.Inner.Auction.TryBuy(default, default).ReturnsForAnyArgs(true);
        this.Window.View.Done.Ask(AuctionRequestKind.Create, new ItemSlot(4U, 3), 50L);
        this.Window.View.Done.Answer(new AuctionReply(AuctionRequestKind.Create, AuctionResultCode.Ok));

        this.Click(Layout.PaneButton);
        this.Click(Layout.PaneButton);

        _session.Inner.Auction.Received(1).TryBuy(11UL, 50L);
    }

    [Fact]
    public void WhenTheChosenOwnListingIsGone_ThePaneButtonSellsAgain()
    {
        _session.Inventory[0] = new ItemSlot(4U, 3);
        this.Window.View.Tab = AuctionTab.Mine;
        this.Window.View.ChosenOwn = 99UL;
        this.Window.View.SellSlot = 0;
        this.Window.View.Price.SetText("500");

        this.Click(Layout.PaneButton);

        this.Window.View.ConfirmSell.Should().BeTrue("the pane asks about the sale it shows");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APressBesideAnOpenList_OnlyClosesIt(bool onBuy)
    {
        this.Click(Layout.Tier);
        ulong chosen = this.Window.View.Chosen;

        this.Click(onBuy ? Layout.PaneButton : Layout.Found(1));

        this.Window.View.Open.Should().Be(AuctionFilter.None);
        this.Window.View.Chosen.Should().Be(chosen);
        this.Window.View.ConfirmBuy.Should().Be(0UL);
    }

    [Fact]
    public void ARefusedPurchase_ShowsNoMoment()
    {
        this.Buy(AuctionResultCode.ListingGone);

        this.Window.View.Done.Shown.Should().BeFalse();
    }

    [Fact]
    public void AnOpenList_TakesArrowsAndEnter_AndTheFirstEscape()
    {
        this.Click(Layout.Tier);
        this.Window.TakesText.Should().BeTrue("the arrows go to the list");
        this.Window.PressTextKey(new(Carbon.Graphics.Windowing.Input.EditingKey.Right));
        this.Window.HandleInput(_session, new HudWindowInput(default, Width, Height, Confirm: true));

        this.Window.View.Tier.Should().Be(0);
        this.Window.View.Open.Should().Be(AuctionFilter.None);

        this.Click(Layout.Sort);
        this.Window.TryEscapeBeforeDetails().Should().BeTrue();
        this.Window.View.Open.Should().Be(AuctionFilter.None);
        this.Window.TryEscapeBeforeDetails().Should().BeFalse("the next one closes the window");
    }

    [Fact]
    public void AllOfAPage_IsOnScreenAtOnce_InsideTheGoods_BesideThePane()
    {
        AuctionLayout layout = Layout;
        RectangleF[] rows = [.. Enumerable.Range(0, AuctionLimits.PageSize).Select(layout.Found)];

        rows.Should().OnlyContain(r => r.Y >= layout.Name.Bottom && r.Bottom <= layout.Pager.Y && r.Right <= layout.Pane.X);
        rows.Should().OnlyContain(r => rows.Count(o => o.X < r.Right && r.X < o.Right && o.Y < r.Bottom && r.Y < o.Bottom) == 1);
        layout.Window.X.Should().BeGreaterThanOrEqualTo(0f);
        layout.Window.Bottom.Should().BeLessThanOrEqualTo(Height);
    }

    private void Buy(AuctionResultCode result)
    {
        _session.Inner.Auction.TryBuy(default, default).ReturnsForAnyArgs(true);
        this.Click(Layout.PaneButton);
        this.Click(Layout.PaneButton);
        _session.Inner.Auction.TryTakeReply(out Arg.Any<AuctionReply>()).Returns(
            call =>
            {
                call[0] = new AuctionReply(AuctionRequestKind.Buy, result);
                return true;
            },
            static _ => false);
        this.Window.Follow(_session, 0f);
    }

    private void Choose(AuctionFilter filter, int choice)
    {
        this.Click(Layout.Chip(filter));
        this.Click(Layout.Option(filter, choice));
    }

    private void Click(RectangleF drawn)
    {
        _clock.Advance(TimeSpan.FromSeconds(0.5));
        this.Window.HandleInput(_session, new HudWindowInput(drawn.Center, Width, Height, LeftPressed: true));
    }
}
