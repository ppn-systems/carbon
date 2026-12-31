// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Items.Exchange;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Gameplay.Targeting;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A frame of the trade, in steady state, allocates nothing: with the window open and with a card waiting.</summary>
[Collection("GameText")]
public sealed class PlayerTradeFrameAllocationTests : IDisposable
{
    private readonly ManualClock _clock = new();
    private readonly WindowRecordStage _stage;
    private readonly StillTrade _trade = new();
    private readonly RecordingWorldSession _world = new();
    private readonly PlayerTradeDriver _interaction;
    private readonly PlayerTargetFrame _targetFrame;

    public PlayerTradeFrameAllocationTests()
    {
        _world.Trade = _trade;
        _stage = new WindowRecordStage(_clock, _world);
        _interaction = new PlayerTradeDriver(_world, _stage.Hud, _clock);
        _targetFrame = new PlayerTargetFrame(_world, _world.Duels, _world.Parties, _world.PlayerTrade, _world.Social, _stage.Hud);
    }

    public void Dispose()
    {
        // The recording session holds nothing: its disposal has finished when it returns.
        _world.DisposeAsync().AsTask().Wait();
        _stage.Dispose();
    }

    [Fact]
    public void AFrame_WithTheTradeWindowOpen_AllocatesNothing()
    {
        PlayerTradeLine[] lines = [new(0, new ItemSlot(7, 3))];
        _trade.Active = View(PlayerTradePhase.Open) with { MyLines = lines, TheirLines = lines };

        this.Frame().Should().Be(0L);
        _stage.Hud.PlayerTradeWindow.Content.Should().NotBeNull();
    }

    [Fact]
    public void AFrame_WithACardWaiting_AllocatesNothing()
    {
        _trade.Active = View(PlayerTradePhase.Requested);
        _trade.Invites = [new PlayerTradeInviteView(9UL, "Ann", _clock.GetUtcNow(), _clock.GetUtcNow().AddSeconds(30))];

        this.Frame().Should().Be(0L);
        _stage.State.TradeRequest.Should().NotBeNull();
    }

    private static PlayerTradeView View(PlayerTradePhase phase) =>
        new(1U, phase, 2UL, "Partner", 1U, default, false, false, false, false, 0L, 0L, [], []);

    private long Frame() => AllocationProbe.Measure(50, warmupIterations: 50, frame =>
    {
        DesktopInputFrame input = default;
        _targetFrame.Prune();
        _interaction.Sync();
        _ = _interaction.Requests.HandleCard(in input, 1280, 720);
        _interaction.HandleWindowInput(in input, 1280, 720);
    }).Bytes;

    private sealed class StillTrade : IPlayerTradeSession
    {
        public PlayerTradeView? Active { get; set; }

        public IReadOnlyList<PlayerTradeInviteView> Invites { get; set; } = [];

        public (PlayerTradeResult Result, DateTimeOffset At) LastEnd => default;

        public bool TryRequest(ulong targetNetworkId) => false;

        public bool TryRespond(ulong requesterNetworkId, bool accept) => false;

        public bool TrySetOffer(PlayerTradeView shown, long gold, ReadOnlySpan<PlayerTradeLine> lines) => false;

        public bool TryLock(PlayerTradeView shown) => false;

        public bool TryUnlock(PlayerTradeView shown) => false;

        public bool TryConfirm(PlayerTradeView shown) => false;

        public bool TryCancel(PlayerTradeView shown) => false;
    }
}
