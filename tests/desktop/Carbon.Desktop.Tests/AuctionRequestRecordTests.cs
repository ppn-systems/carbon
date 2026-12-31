// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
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

/// <summary>What every click of the auction window asks of the server, taken before the window was redrawn (prompt 334).</summary>
[Collection("GameText")]
public sealed class AuctionRequestRecordTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const uint Wood = 4U;

    private readonly SubstituteWorldSession _session = new();
    private readonly ManualClock _clock = new();
    private readonly HudOverlayRenderer _hud;

    public AuctionRequestRecordTests()
    {
        _session.Inner.Items.Returns(new SyncedItemCatalog());
        _session.Inner.LocalPlayerGold.Returns(100_000L);
        _hud = new HudOverlayRenderer(_session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), new HudUiState(), time: _clock);
        _session.Inventory[PlayerInventoryLayout.HotbarCount] = new ItemSlot(Wood, 4);
    }

    private AuctionWindow Window => _hud.AuctionWindow;

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void Searching_AsksWhatItAsked()
    {
        this.Show();
        AuctionLayout layout = AuctionLayout.For(Width, Height);

        this.Choose(layout, AuctionFilter.Category, 1).Should().Be("TrySearch(0,Resource,255,EndingSoon)");
        this.Choose(layout, AuctionFilter.Tier, 1).Should().Be("TrySearch(0,Resource,0,EndingSoon)");
        this.Choose(layout, AuctionFilter.Sort, 1).Should().Be("TrySearch(0,Resource,0,PriceAscending)");
        this.Wheel(1).Should().Be("TrySearch(1,Resource,0,PriceAscending)");
        this.Click(Carbon.Desktop.Ui.Controls.UiPager.NextRect(layout.Pager)).Should().Be("TrySearch(1,Resource,0,PriceAscending)");
    }

    [Fact]
    public void Buying_AsksOnTheSecondClick_AndNeverOwnListings()
    {
        this.Show();
        AuctionLayout layout = AuctionLayout.For(Width, Height);

        this.Click(layout.PaneButton).Should().BeEmpty("the first click asks");
        this.Click(layout.PaneButton).Should().Be("TryBuy(11,50)");
        this.Click(layout.Found(1)).Should().BeEmpty();
        this.Click(layout.PaneButton).Should().BeEmpty("it is the player's own");
        this.Click(layout.PaneButton).Should().BeEmpty("it is the player's own");
    }

    [Fact]
    public void OwnPage_AsksOnTheSecondClick()
    {
        this.Show();
        this.Window.View.Tab = AuctionTab.Mine;
        AuctionLayout layout = AuctionLayout.For(Width, Height);

        this.Click(layout.Mine(0)).Should().BeEmpty();
        this.Click(layout.PaneButton).Should().BeEmpty();
        this.Click(layout.PaneButton).Should().Be("TryCancel(7)");
        this.Click(layout.Bag.SlotRect(PlayerInventoryLayout.HotbarCount)).Should().BeEmpty();
        this.Window.View.Price.SetText("100");
        this.Click(layout.PaneButton).Should().BeEmpty();
        this.Click(layout.PaneButton).Should().Be($"TryCreate({PlayerInventoryLayout.HotbarCount},{Wood},4,100)");
    }

    [Fact]
    public void Claims_AskAtOnce()
    {
        this.Show();
        this.Window.View.Tab = AuctionTab.Claims;

        this.Click(AuctionLayout.For(Width, Height).ClaimButton(0)).Should().Be("TryClaim(21)");
    }

    private void Show()
    {
        ItemSlot wood = new(Wood, 3);
        this.Window.Show(new AuctionContents(
            new AuctionTerms(5, 2, 1L, 1L, 100_000_000L, 10), 0, 50,
            [new AuctionEntry(11UL, 50L, 600, "Ann", false, wood), new AuctionEntry(12UL, 60L, 600, "Me", true, wood)],
            [new AuctionEntry(7UL, 50L, 600, "Me", true, wood)],
            [new AuctionEntry(21UL, 0L, 0, string.Empty, true, wood)]));
        this.Window.Follow(_session, 0f);
        _session.Inner.Auction.ClearReceivedCalls();
    }

    private string Click(RectangleF drawn)
    {
        _clock.Advance(TimeSpan.FromSeconds(0.5));
        this.Window.HandleInput(_session, new HudWindowInput(drawn.Center, Width, Height, LeftPressed: true));
        return this.Asked();
    }

    private string Choose(AuctionLayout layout, AuctionFilter filter, int choice)
    {
        this.Click(layout.Chip(filter)).Should().BeEmpty("a chip opens its list");
        return this.Click(layout.Option(filter, choice));
    }

    private string Wheel(int step)
    {
        this.Window.HandleInput(_session, new HudWindowInput(new Vector2(Width * 0.5f, Height * 0.5f), Width, Height, Wheel: step));
        return this.Asked();
    }

    private string Asked()
    {
        string asked = string.Join(' ', _session.Inner.Auction.ReceivedCalls()
            .Where(static c => c.GetMethodInfo().Name is "TrySearch" or "TryBuy" or "TryCancel" or "TryCreate" or "TryClaim")
            .Select(static c => c.GetMethodInfo().Name + "(" + string.Join(',', c.GetArguments().Select(Said)) + ")"));
        _session.Inner.Auction.ClearReceivedCalls();
        return asked;
    }

    private static string Said(object? argument) => argument is AuctionSearch search
        ? $"{search.Page},{search.Category},{search.Tier},{search.Sort}"
        : Convert.ToString(argument, System.Globalization.CultureInfo.InvariantCulture)!;
}
