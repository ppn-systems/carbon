// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Profiles.C2S;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Connection.Transport;
using Carbon.Desktop.Tests.Live;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>How the connection sends, and what a failed send or a failed sign-in may close.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class ConnectionSenderTests
{
    [Fact]
    public async Task SendGameplayAsync_WithoutUdp_GoesOverTcp()
    {
        LiveServer server = await LiveServer.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = server.ConfigureAwait(true);
        ServerConnection connection = Connection();
        await using ConfiguredAsyncDisposable scope = connection.ConfigureAwait(true);
        _ = await connection.OpenAsync("127.0.0.1", server.TcpPort, static () => { }, CancellationToken.None).ConfigureAwait(true);
        connection.IsUdpActive.Should().BeFalse();

        using (PacketScope<CheckProfileStatus> lease = PacketFactory<CheckProfileStatus>.Acquire())
        {
            lease.Value.ProfileName = "nobody";
            lease.Value.ClientProtocolVersion = WireProtocol.Version;
            await connection.Sender.SendGameplayAsync(lease.Value, DeliveryMethod.UnreliableSequenced, channel: 1).ConfigureAwait(true);
        }

        await Eventually.UntilAsync(() => server.Sent.Contains(typeof(CheckProfileStatus)), "the packet arrives over TCP").ConfigureAwait(true);
    }

    [Fact]
    public async Task DropAsync_OfALinkThatWasReplaced_LeavesTheNewOneAlone()
    {
        LiveServer server = await LiveServer.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = server.ConfigureAwait(true);
        ServerConnection connection = Connection();
        await using ConfiguredAsyncDisposable scope = connection.ConfigureAwait(true);
        TcpSession current = await connection.OpenAsync("127.0.0.1", server.TcpPort, static () => { }, CancellationToken.None).ConfigureAwait(true);
        using TcpSession old = new(new TransportOptions(), new SessionState());

        await connection.DropAsync(old).ConfigureAwait(true);

        connection.Tcp.Should().BeSameAs(current);
        connection.IsConnected.Should().BeTrue();
        connection.State.Phase.Should().Be(ConnectionPhase.Linked);

        await connection.DropAsync(current).ConfigureAwait(true);

        connection.Tcp.Should().BeNull();
        connection.State.Phase.Should().Be(ConnectionPhase.Offline);
    }

    [Fact]
    public async Task Fault_OfAnOldLink_ChangesNothing()
    {
        ManualClock clock = new();
        TransportLinks links = new(null, (_, _) => { }, (_, _) => { }, clock);
        await using ConfiguredAsyncDisposable scope = links.ConfigureAwait(true);
        ConnectionState state = new(clock);
        state.Connecting();
        state.Linked();
        state.SignedIn();
        state.EnteredWorld();
        ConnectionSender sender = new(links, state, CancellationToken.None);
        using TcpSession old = new(new TransportOptions(), new SessionState());
        using DatagramSession oldDatagrams = new(old);
        bool dropped = false;

        await sender.DropTcpAsync(old).ConfigureAwait(true);
        await links.Udp.DropAsync(oldDatagrams, () => dropped = true, CancellationToken.None).ConfigureAwait(true);

        state.Phase.Should().Be(ConnectionPhase.InWorld);
        dropped.Should().BeFalse();
    }

    [Fact]
    public async Task OpenAsync_AfterShutDown_ConnectsNothing()
    {
        ServerConnection connection = Connection();
        await connection.ShutDownAsync(static () => { }).ConfigureAwait(true);

        Func<Task> open = () => connection.OpenAsync("127.0.0.1", 1, static () => { }, CancellationToken.None);

        await open.Should().ThrowAsync<ObjectDisposedException>().ConfigureAwait(true);
    }

    private static ServerConnection Connection() =>
        new(null, (_, _) => { }, (_, _) => { }, _ => { }, new ManualClock(), CancellationToken.None);
}
