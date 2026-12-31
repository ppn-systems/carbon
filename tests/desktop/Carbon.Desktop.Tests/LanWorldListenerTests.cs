// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Discovery;
using Carbon.Desktop.Networking.Singleplayer.Discovery;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The listener over the loopback interface, on a port of its own (ADR-203 D11).</summary>
public sealed class LanWorldListenerTests
{
    private readonly ManualClock _clock = new();

    private static byte[] Call(string name)
    {
        byte[] datagram = new byte[LanCall.MaxBytes];
        return datagram[..LanCallCodec.Write(new LanCall(1, name, 57210, 1, 8), datagram)];
    }

    [Fact]
    public async Task Listen_AfterHostileDatagrams_StillHearsAWorld()
    {
        using LanWorldListener listener = new(new IPEndPoint(IPAddress.Loopback, 0), _clock);
        listener.Listen();
        using Socket sender = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        IPEndPoint to = listener.Local!;

        _ = sender.SendTo([], to);
        _ = sender.SendTo(new byte[4000], to);
        _ = sender.SendTo([.. Call("half")[..^2]], to);
        _ = sender.SendTo(Call("Valley"), to);
        await Eventually.UntilAsync(() => listener.Collect().Count > 0, "the call is heard").ConfigureAwait(true);

        listener.Collect().Should().ContainSingle().Which.Should().BeEquivalentTo(new { Name = "Valley", Host = "127.0.0.1", Port = 57210 });
    }

    [Fact]
    public async Task StopListening_ForgetsWhatWasHeard_AndHearsNothingMore()
    {
        using LanWorldListener listener = new(new IPEndPoint(IPAddress.Loopback, 0), _clock);
        listener.Listen();
        using Socket sender = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        IPEndPoint to = listener.Local!;
        _ = sender.SendTo(Call("Valley"), to);
        await Eventually.UntilAsync(() => listener.Collect().Count > 0, "the call is heard").ConfigureAwait(true);

        listener.StopListening();

        listener.Collect().Should().BeEmpty();
        listener.Local.Should().BeNull();
    }

    [Fact]
    public void Listen_OnAPortHeldAlone_IsDeafAndDoesNotThrow()
    {
        using Socket holder = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ExclusiveAddressUse = true };
        holder.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        using LanWorldListener listener = new((IPEndPoint)holder.LocalEndPoint!, _clock);

        Action listen = listener.Listen;

        listen.Should().NotThrow();
        listener.IsDeaf.Should().BeTrue();
    }
}
