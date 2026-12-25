// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Maps.Building;
using Carbon.Graphics.OpenGL.Abstractions;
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
    private readonly SteppedTime _time = new();
    private readonly TradeInteraction _interaction;

    public TraderRestockTests()
    {
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state, uiSettings: new UiSettings());
        _session.Inner.Trading.Returns(_trading);
        _session.Inner.RemoteEntities.Returns(new List<RemoteEntityView> { new(Trader, EntityKind.Npc, "trader", Vector2.Zero, Vector2.Zero, 20f, 100f, 100f) });
        _trading.TryOpen(Trader).Returns(true);
        _interaction = new TradeInteraction(_session, _hud, new DesktopOptions(), static (in _) => true, static () => false, static () => { }, _time);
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
        _ = _state.TradeBasket.AddFromStock(0, _state.Trader!, 1);
        _interaction.Sync(1);
        _trading.DidNotReceive().TryOpen(Trader);

        this.Open(Stock(TraderKind.Merchant, epoch: 1, secondsLeft: -1));
        _interaction.Sync(2);
        _interaction.Sync(3);
        _trading.Received(1).TryOpen(Trader);

        TraderView restocked = Stock(TraderKind.Merchant, epoch: 2, secondsLeft: 60, itemId: 2);
        this.Open(restocked);

        _state.Trader.Should().BeSameAs(restocked);
        _state.TradeBasket.BuyLines.Should().BeEmpty("the trader no longer offers what was in the cart");
        _trading.Received(1).TryOpen(Trader);
    }

    [Fact]
    public void Sync_NoNewStockArrives_AsksAgainAfterFiveSecondsAndNotEveryFrame()
    {
        this.Open(Stock(TraderKind.Merchant, epoch: 1, secondsLeft: -1));
        _time.Advance(TimeSpan.FromSeconds(4));
        _interaction.Sync(1);
        _trading.Received(1).TryOpen(Trader);

        _time.Advance(TimeSpan.FromSeconds(2));
        _interaction.Sync(2);
        _interaction.Sync(3);

        _trading.Received(2).TryOpen(Trader);
    }

    [Fact]
    public void Sync_TraderIsBeyondTheServersReach_AsksOnlyOnceBackWithinIt()
    {
        // The window stays open a little farther than the server answers.
        this.Stand(StationReach.NpcPx + 5f);
        this.Open(Stock(TraderKind.Merchant, epoch: 1, secondsLeft: -1));

        _state.Trader.Should().NotBeNull();
        _trading.DidNotReceive().TryOpen(Trader);

        this.Stand(StationReach.NpcPx - 5f);
        _interaction.Sync(1);

        _trading.Received(1).TryOpen(Trader);
    }

    [Fact]
    public void Sync_WanderingTraderTimeIsUp_AsksForNothing()
    {
        this.Open(Stock(TraderKind.None, epoch: 1, secondsLeft: -1));

        _trading.DidNotReceive().TryOpen(Trader);
    }

    private static TraderView Stock(TraderKind kind, long epoch, int secondsLeft, ushort itemId = 1) =>
        new(Trader, kind, epoch, DateTimeOffset.UtcNow.AddSeconds(secondsLeft), [itemId], [5], [10], [10], [], [], CanRepair: false);

    private void Stand(float distance) => _session.Inner.LocalPlayerInterpolatedPosition.Returns(new Vector2(distance, 0f));

    private void Open(TraderView view)
    {
        _trading.ActiveTrader.Returns(view);
        _interaction.Sync(0);
    }

    private sealed class SteppedTime : TimeProvider
    {
        private TimeSpan _passed;
        private readonly DateTimeOffset _start = DateTimeOffset.UtcNow;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _passed.Ticks;

        public override DateTimeOffset GetUtcNow() => _start + _passed;

        public void Advance(TimeSpan step) => _passed += step;
    }
}
