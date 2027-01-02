// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Networking.Connection;
using Carbon.App.Networking.Connection.Auth;
using Carbon.Desktop.Tests.Live;
using Carbon.Testing;
using FluentAssertions;
using Nalix.SDK.Transport;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The frame's step of the connection: one "connection lost" per drop, a first try after 1 s, one reconnect in flight at a
/// time, then 1.5 s / 3 s / 5 s / 8 s, and UDP's own waits. No TCP session means "disconnected".
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class ServerConnectionTests : IAsyncDisposable
{
    private readonly ManualClock _clock = new();
    private readonly ServerConnection _connection;
    private int _lost;
    private int _reconnects;
    private readonly TaskCompletionSource _hangingReconnect = new();
    private bool _reconnectHangs = true;

    public ServerConnectionTests() => _connection = this.Connection((_, _) => { });

    [Fact]
    public void Step_AfterDrop_ReportsLossOnceAndTriesAfterOneSecond()
    {
        EnterWorld(_connection);

        this.Tick(0f);
        this.Tick(0.9f);

        _lost.Should().Be(1, "the loss is reported once per drop");
        _reconnects.Should().Be(0, "the first try waits 1 s");

        this.Tick(0.2f);

        _reconnects.Should().Be(1);
        _connection.State.Phase.Should().Be(ConnectionPhase.Reconnecting);
    }

    [Fact]
    public void Step_WhileReconnectInFlight_StartsNoOther()
    {
        EnterWorld(_connection);
        this.Tick(0f);
        this.Tick(1.1f);

        this.Tick(10f);
        this.Tick(10f);

        _reconnects.Should().Be(1);
    }

    [Fact]
    public void Step_FailedTries_WaitOneThenOnePointFiveThreeFiveAndEightSeconds()
    {
        _reconnectHangs = false;
        EnterWorld(_connection);
        this.Tick(0f);
        _lost.Should().Be(1);

        float[] waits = [1f, 1.5f, 3f, 5f, 8f, 8f, 8f];
        for (int i = 0; i < waits.Length; i++)
        {
            this.Tick(waits[i] - 0.1f);
            _reconnects.Should().Be(i, "try {0} waits {1} s", i + 1, waits[i]);
            this.Tick(0.2f);
            _reconnects.Should().Be(i + 1);
        }

        _lost.Should().Be(1);
    }

    [Fact]
    public async Task Step_UdpFails_WaitsTheScheduledDelayThenOnePointFiveThreeSixAndEightSeconds()
    {
        LiveServer server = await LiveServer.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = server.ConfigureAwait(true);
        int tries = 0;
        ServerConnection connection = this.Connection((_, _) =>
        {
            tries++;
            throw new InvalidOperationException("no datagrams here");
        });
        await using ConfiguredAsyncDisposable scope = connection.ConfigureAwait(true);
        TcpSession tcp = await connection.OpenAsync("127.0.0.1", server.TcpPort, static () => { }, CancellationToken.None)
            .ConfigureAwait(true);
        tcp.IsConnected.Should().BeTrue();
        connection.State.SignedIn().Should().BeTrue();
        connection.State.EnteredWorld().Should().BeTrue();

        float[] waits = [1.5f, 1.5f, 3f, 6f, 8f, 8f];
        for (int i = 0; i < waits.Length; i++)
        {
            Step(waits[i] - 0.1f);
            tries.Should().Be(i, "try {0} waits {1} s", i + 1, waits[i]);
            Step(0.2f);
            tries.Should().Be(i + 1);
        }

        void Step(float seconds)
        {
            _clock.Advance(TimeSpan.FromSeconds(seconds));
            connection.Step(hasHero: true, () => _lost++, this.StartReconnect);
        }
    }

    [Fact]
    public void Step_SignedOutOrNoCharacter_DoesNothing()
    {
        EnterWorld(_connection);
        _connection.Step(hasHero: false, () => _lost++, this.StartReconnect);
        _connection.State.SignOut();
        this.Tick(5f);

        _lost.Should().Be(0);
        _reconnects.Should().Be(0);
    }

    [Fact]
    public void Step_AfterTheLinksWereCut_ReportsNoLoss()
    {
        EnterWorld(_connection);
        _connection.State.LinksCut(TimeSpan.FromSeconds(0.5));

        this.Tick(0.6f);

        _lost.Should().Be(0, "a cut link skips the loss notice");
        _reconnects.Should().Be(1);
    }

    [Fact]
    public async Task Reconnect_ServerCannotProveThePinnedKey_GivesUpAndSaysUnreachable()
    {
        LiveServer server = await LiveServer.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = server.ConfigureAwait(true);
        List<HudNotice> notices = [];
        ServerConnection connection = new(
            new string('5', 64), (_, _) => { }, (_, _) => { }, notices.Add, _clock, CancellationToken.None);
        await using ConfiguredAsyncDisposable connected = connection.ConfigureAwait(true);
        connection.SignIn.KeepPassword("127.0.0.1", server.TcpPort, "hero", "password");
        HeroRejoin hero = new(() => true, (_, _, _) => Task.FromResult(true));
        Task reconnect = Task.CompletedTask;
        int tries = 0;
        Task Reconnect()
        {
            tries++;
            return reconnect = connection.Reconnect.RunAsync(hero);
        }

        EnterWorld(connection);
        connection.Step(hasHero: true, () => { }, Reconnect);
        _clock.Advance(TimeSpan.FromSeconds(1.1));
        connection.Step(hasHero: true, () => { }, Reconnect);
        await reconnect.ConfigureAwait(true);
        _clock.Advance(TimeSpan.FromSeconds(30));
        connection.Step(hasHero: true, () => { }, Reconnect);

        tries.Should().Be(1, "a server that cannot prove its key is not a lost line");
        connection.State.Phase.Should().Be(ConnectionPhase.GivenUp);
        notices.Should().Equal(HudNotice.Error(GameText.Get("auth.server_unreachable")));
    }

    public async ValueTask DisposeAsync() => await _connection.DisposeAsync().ConfigureAwait(true);

    private ServerConnection Connection(Action<DatagramSession, Nalix.SDK.Transport.Extensions.CompositeSubscription> subscribeUdp) =>
        new(null, (_, _) => { }, subscribeUdp, _ => { }, _clock, CancellationToken.None);

    // The hero is in the world, as far as the state knows.
    private static void EnterWorld(ServerConnection connection)
    {
        connection.State.Connecting();
        connection.State.Linked();
        connection.State.SignedIn();
        connection.State.EnteredWorld().Should().BeTrue();
    }

    private void Tick(float seconds)
    {
        _clock.Advance(TimeSpan.FromSeconds(seconds));
        _connection.Step(hasHero: true, () => _lost++, this.StartReconnect);
    }

    private Task StartReconnect()
    {
        _reconnects++;
        return _reconnectHangs ? _hangingReconnect.Task : Task.CompletedTask;
    }
}
