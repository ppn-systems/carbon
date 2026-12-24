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
using Carbon.Items.Containers;
using Carbon.Testing;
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
    private readonly AuctionInteraction _interaction;
    private readonly ManualClock _clock = new();
    private readonly HudOverlayRenderer _hud;

    public AuctionConfirmTests()
    {
        _session.Inner.Items.Returns(new SyncedItemCatalog());
        _session.Inner.LocalPlayerGold.Returns(100L);
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), Substitute.For<IVectorArtLibrary>(), _state, uiSettings: new UiSettings());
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
        (float ox, float oy) = AuctionLayout.Origin(Width, Height);

        this.Click(AuctionLayout.CancelRect(ox, oy, 0));
        _session.Inner.Auction.DidNotReceiveWithAnyArgs().TryCancel(default);
        _clock.Advance(TimeSpan.FromSeconds(1.0));
        this.Click(AuctionLayout.CancelRect(ox, oy, 0));

        _session.Inner.Auction.Received(1).TryCancel(7UL);
    }

    [Fact]
    public void Buy_MoreGoldThanThePlayerHas_AsksNothingAndSendsNothing()
    {
        _state.Auction = Contents(found: [new AuctionEntry(9UL, 101L, 60, "Ann", false, ItemSlot.Empty)]);
        (float ox, float oy) = AuctionLayout.Origin(Width, Height);

        this.Click(AuctionLayout.BuyRect(ox, oy, 0));
        this.Click(AuctionLayout.BuyRect(ox, oy, 0));

        Assert.Equal(0UL, _state.AuctionView.ConfirmBuy);
        _session.Inner.Auction.DidNotReceiveWithAnyArgs().TryBuy(default, default);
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
        Height,
        0.016f);
}
