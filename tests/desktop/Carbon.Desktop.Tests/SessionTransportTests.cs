// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Live;
using FluentAssertions;
using Nalix.SDK.Transport;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Characterizes the TCP reconnect timers that moved from <c>MultiplayerSession.MonitorConnectionHealth</c>: one
/// "connection lost" per drop, a first try after 1 s, one reconnect in flight at a time, then 1.5 s / 3 s / 5 s / 8 s
/// backoff. Runs without sockets (no TCP session means "disconnected").
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class SessionTransportTests : IAsyncDisposable
{
    private readonly SessionTransport _connection = new(null, (_, _) => { }, (_, _) => { }, () => true, () => false, CancellationToken.None);
    private int _lost;
    private int _reconnects;
    private readonly TaskCompletionSource _hangingReconnect = new();
    private bool _reconnectHangs = true;

    [Fact]
    public void MonitorHealth_AfterDrop_ReportsLossOnceAndTriesAfterOneSecond()
    {
        _connection.OnEnteredWorld();

        this.Tick(0.5f);
        this.Tick(0.4f);

        _lost.Should().Be(1, "the loss is reported once per drop");
        _reconnects.Should().Be(0, "the first try waits 1 s");

        this.Tick(0.2f);

        _reconnects.Should().Be(1);
        _connection.IsTcpReconnectInFlight.Should().BeTrue();
    }

    [Fact]
    public void MonitorHealth_WhileReconnectInFlight_StartsNoOther()
    {
        _connection.OnEnteredWorld();
        this.Tick(1.1f);

        this.Tick(10f);
        this.Tick(10f);

        _reconnects.Should().Be(1);
    }

    [Fact]
    public void MonitorHealth_FailedTries_BackOffOnePointFiveThenThreeSeconds()
    {
        _reconnectHangs = false;
        _connection.OnEnteredWorld();
        this.Tick(1.1f);
        _connection.IsTcpReconnectInFlight.Should().BeFalse("the flag clears when the reconnect returns");

        this.Tick(1.4f);
        _reconnects.Should().Be(1, "the second try waits 1.5 s");
        this.Tick(0.2f);
        _reconnects.Should().Be(2);

        this.Tick(2.9f);
        _reconnects.Should().Be(2, "the third try waits 3 s");
        this.Tick(0.2f);
        _reconnects.Should().Be(3);
        _lost.Should().Be(1);
    }

    [Fact]
    public void MonitorHealth_AutoReconnectDisabledOrNoCharacter_DoesNothing()
    {
        _connection.OnEnteredWorld();
        _connection.MonitorHealth(5f, hasActiveCharacter: false, () => _lost++, this.StartReconnect);
        _connection.DisableAutoReconnect();
        this.Tick(5f);

        _lost.Should().Be(0);
        _reconnects.Should().Be(0);
    }

    [Fact]
    public void ScheduleTcpReconnect_TreatsTcpAsAlreadyLost()
    {
        _connection.OnEnteredWorld();
        _connection.ScheduleTcpReconnect(0.5f);

        this.Tick(0.6f);

        _lost.Should().Be(0, "a scheduled reconnect skips the loss notice");
        _reconnects.Should().Be(1);
    }

    [Fact]
    public void MonitorHealth_FailedTries_WaitOneThenOnePointFiveThreeFiveAndEightSeconds()
    {
        _reconnectHangs = false;
        _connection.OnEnteredWorld();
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
    public async Task MonitorHealth_UdpFails_WaitsTheScheduledDelayThenOnePointFiveThreeSixAndEightSeconds()
    {
        LiveServer server = await LiveServer.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = server.ConfigureAwait(true);
        int tries = 0;
        SessionTransport connection = new(
            null, (_, _) => { }, (_, _) => { tries++; throw new InvalidOperationException("no datagrams here"); },
            () => true, () => false, CancellationToken.None);
        await using ConfiguredAsyncDisposable scope = connection.ConfigureAwait(true);
        TcpSession tcp = await connection.EnsureTcpConnectedAsync("127.0.0.1", server.TcpPort, static () => { }, CancellationToken.None)
            .ConfigureAwait(true);
        tcp.IsConnected.Should().BeTrue();
        connection.IsSignedIn = true;
        connection.ScheduleUdpReconnect(1.5f);

        float[] waits = [1.5f, 1.5f, 3f, 6f, 8f, 8f];
        for (int i = 0; i < waits.Length; i++)
        {
            Step(waits[i] - 0.1f);
            tries.Should().Be(i, "try {0} waits {1} s", i + 1, waits[i]);
            Step(0.2f);
            tries.Should().Be(i + 1);
        }

        void Step(float dt) => connection.MonitorHealth(dt, hasActiveCharacter: true, () => _lost++, this.StartReconnect);
    }

    public async ValueTask DisposeAsync() => await _connection.DisposeAsync().ConfigureAwait(true);

    private void Tick(float dt) => _connection.MonitorHealth(dt, hasActiveCharacter: true, () => _lost++, this.StartReconnect);

    private Task StartReconnect()
    {
        _reconnects++;
        return _reconnectHangs ? _hangingReconnect.Task : Task.CompletedTask;
    }
}
