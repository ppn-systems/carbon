// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Carbon.Contracts.Common.Discovery;
using Carbon.Runtime.Lifecycle.Singleplayer;
using Carbon.Runtime.Networking;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The calls of an open world (ADR-203 D10): when they go out, where to, and what a network that fails costs.</summary>
public sealed class WorldCallTests : IDisposable
{
    private readonly TimerClock _clock = new(new DateTimeOffset(2026, 6, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly RecordingWire _wire = new();
    private readonly LineLogger _log = new();
    private byte _players = 1;

    public void Dispose() => _wire.Dispose();

    private LanWorldBeacon Caller() => new(() => new LanCall(1, "Valley", 57210, _players, 8), _wire, _clock, _log);

    [Fact]
    public void Start_CallsAtOnceAndThenEveryInterval_WithWhatHoldsThen()
    {
        using LanWorldBeacon caller = this.Caller();

        caller.Start();
        _players = 2;
        _clock.Advance(LanCall.Interval - TimeSpan.FromMilliseconds(1));
        _wire.Sent.Should().ContainSingle();
        _clock.Advance(TimeSpan.FromMilliseconds(1));
        _clock.Advance(LanCall.Interval);

        _wire.Sent.Select(c => c.Players).Should().Equal(1, 2, 2);
    }

    [Fact]
    public void Stop_SendsNothingMore_AndStartCallsAgain()
    {
        using LanWorldBeacon caller = this.Caller();
        caller.Start();

        caller.Stop();
        _clock.Advance(LanCall.Interval * 3);
        _wire.Sent.Should().ContainSingle();
        caller.Start();
        _clock.Advance(LanCall.Interval);

        _wire.Sent.Should().HaveCount(3, "one chain of calls, not two");
    }

    [Fact]
    public void Dispose_WhenTheHostEnds_NothingIsSentAgain()
    {
        LanWorldBeacon caller = this.Caller();
        caller.Start();

        caller.Dispose();
        caller.Start();
        _clock.Advance(LanCall.Interval * 3);

        _wire.Sent.Should().ContainSingle();
        _wire.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public void Start_WhenSendingFails_GoesOnAndSaysItOnce()
    {
        _wire.Fault = new InvalidOperationException("no network");
        using LanWorldBeacon caller = this.Caller();

        caller.Start();
        _clock.Advance(LanCall.Interval);
        _clock.Advance(LanCall.Interval);

        _log.Lines.Should().ContainSingle();
        _wire.Tries.Should().Be(3);
    }

    [Fact]
    public void Wire_ADatagram_ReachesAPortOfThisMachine()
    {
        using Socket heard = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 30000 };
        heard.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        using UdpLanBeaconWire wire = new(() => LanBroadcastTargets.Own(heard.LocalEndPoint!.ToString()!), _log);

        wire.Send([1, 2, 3]);

        byte[] buffer = new byte[16];
        buffer[..heard.Receive(buffer)].Should().Equal(1, 2, 3);
        _log.Lines.Should().BeEmpty();
    }

    [Fact]
    public void Wire_WithNowhereToSendAndARefusedAddress_SaysItOnce()
    {
        using UdpLanBeaconWire wire = new(static () => [], _log);

        wire.Send([1]);
        wire.Send([1]);

        _log.Lines.Should().ContainSingle();
    }

    [Theory]
    [InlineData("127.0.0.1:4000", 1)]
    [InlineData("192.168.1.255:4000", 0)]
    [InlineData("255.255.255.255:57212", 0)]
    [InlineData("127.0.0.1", 0)]
    [InlineData("nonsense", 0)]
    public void Own_TakesOnlyAPortOfThisMachine(string callTo, int targets) => LanBroadcastTargets.Own(callTo).Should().HaveCount(targets);

    [Fact]
    public void Pick_CallsTheBroadcastOfEveryNearNetwork_AndNoPublicOne()
    {
        List<IPEndPoint> picked = LanBroadcastTargets.Pick(
        [
            (IPAddress.Parse("192.168.1.20"), IPAddress.Parse("255.255.255.0")),
            (IPAddress.Parse("192.168.1.21"), IPAddress.Parse("255.255.255.0")),
            (IPAddress.Parse("26.10.20.30"), IPAddress.Parse("255.0.0.0")),
            (IPAddress.Parse("100.101.102.103"), IPAddress.Parse("255.255.255.255")),
            (IPAddress.Parse("169.254.3.4"), IPAddress.Parse("255.255.0.0")),
            (IPAddress.Parse("203.0.113.5"), IPAddress.Parse("255.255.255.0")),
            (IPAddress.Loopback, IPAddress.Parse("255.0.0.0")),
            (IPAddress.Parse("10.1.2.3"), IPAddress.Any),
        ]);

        picked.Should().Equal(
            new IPEndPoint(IPAddress.Parse("192.168.1.255"), LanCall.ListenPort),
            new IPEndPoint(IPAddress.Parse("26.255.255.255"), LanCall.ListenPort));
    }

    private sealed class RecordingWire : ILanBeaconWire
    {
        public List<LanCall> Sent { get; } = [];

        public Exception? Fault { get; set; }

        public int Tries { get; private set; }

        public bool IsDisposed { get; private set; }

        public void Send(ReadOnlySpan<byte> datagram)
        {
            this.Tries++;
            if (this.Fault is { } fault)
            {
                throw fault;
            }

            LanCallCodec.TryRead(datagram, out LanCall call).Should().BeTrue();
            this.Sent.Add(call);
        }

        public void Dispose() => this.IsDisposed = true;
    }

    private sealed class LineLogger : ILogger
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            this.Lines.Add(formatter(state, exception));
    }
}
