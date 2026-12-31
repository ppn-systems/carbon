// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Building;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>An open trader window asks for the new stock when the restock time is up, and again if no answer comes.</summary>
public sealed class TraderRestockTests : IDisposable
{
    private const ulong Trader = 7UL;

    private readonly SubstituteWorldSession _session = new();
    private readonly ITraderSession _trading = Substitute.For<ITraderSession>();
    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;
    private readonly ManualClock _time = new();

    public TraderRestockTests()
    {
        _session.Inner.Trading.Returns(_trading);
        _hud = new HudOverlayRenderer(_session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), _state, time: _time);
        _session.Inner.ChunkWorld.Returns(FlatGround.Plain(reach: 16));
        _session.Inner.RemoteEntities.Returns(new List<RemoteEntityView> { new(Trader, EntityKind.Npc, "trader", Vector2.Zero, Vector2.Zero, 20f, 100f, 100f) });
        _trading.TryOpen(Trader).Returns(true);
    }

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void Sync_RestockTimeIsUp_AsksOnceAndTheBasketFollowsTheNewStock()
    {
        this.Open(Stock(TraderKind.Merchant, epoch: 1, secondsLeft: 60));
        _ = _hud.TradeWindow.Basket.Cart.AddFromStock(0, _hud.TradeWindow.Content!, 1);
        _hud.TradeWindow.Sync(_session, 0f);
        _trading.DidNotReceive().TryOpen(Trader);

        this.Open(Stock(TraderKind.Merchant, epoch: 1, secondsLeft: -1));
        _hud.TradeWindow.Sync(_session, 0f);
        _hud.TradeWindow.Sync(_session, 0f);
        _trading.Received(1).TryOpen(Trader);

        TraderView restocked = Stock(TraderKind.Merchant, epoch: 2, secondsLeft: 60, itemId: 2);
        this.Open(restocked);

        _hud.TradeWindow.Content.Should().BeSameAs(restocked);
        _hud.TradeWindow.Basket.Cart.Lines.Should().BeEmpty("the trader no longer offers what was in the cart");
        _trading.Received(1).TryOpen(Trader);
    }

    [Fact]
    public void Sync_NoNewStockArrives_AsksAgainAfterFiveSecondsAndNotEveryFrame()
    {
        this.Open(Stock(TraderKind.Merchant, epoch: 1, secondsLeft: -1));
        _time.Advance(TimeSpan.FromSeconds(4));
        _hud.TradeWindow.Sync(_session, 0f);
        _trading.Received(1).TryOpen(Trader);

        _time.Advance(TimeSpan.FromSeconds(2));
        _hud.TradeWindow.Sync(_session, 0f);
        _hud.TradeWindow.Sync(_session, 0f);

        _trading.Received(2).TryOpen(Trader);
    }

    [Fact]
    public void Sync_TraderIsBeyondTheServersReach_AsksOnlyOnceBackWithinIt()
    {
        // The window stays open a little farther than the server answers.
        this.Stand(InteractionReach.TalkPx + 5f);
        this.Open(Stock(TraderKind.Merchant, epoch: 1, secondsLeft: -1));

        _hud.TradeWindow.Content.Should().NotBeNull();
        _trading.DidNotReceive().TryOpen(Trader);

        this.Stand(InteractionReach.TalkPx - 5f);
        _hud.TradeWindow.Sync(_session, 0f);

        _trading.Received(1).TryOpen(Trader);
    }

    [Fact]
    public void Sync_WanderingTraderTimeIsUp_AsksForNothing()
    {
        this.Open(Stock(TraderKind.None, epoch: 1, secondsLeft: -1));

        _trading.DidNotReceive().TryOpen(Trader);
    }

    private static TraderView Stock(TraderKind kind, long epoch, int secondsLeft, ushort itemId = 1) =>
        TraderViews.Of(Trader, kind, epoch, ManualClock.DefaultStart.AddSeconds(secondsLeft), [itemId], [5], [10], [], [], canRepair: false);

    private void Stand(float distance) => _session.Inner.LocalPlayerInterpolatedPosition.Returns(new Vector2(distance, 0f));

    private void Open(TraderView view)
    {
        _trading.ActiveTrader.Returns(view);
        _hud.TradeWindow.Sync(_session, 0f);
    }
}
