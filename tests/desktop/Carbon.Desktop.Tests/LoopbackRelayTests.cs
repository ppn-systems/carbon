// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The relay the live tests put between a client and a server: a late line, not a slow one.</summary>
public sealed class LoopbackRelayTests
{
    [Fact]
    public async Task ServerDelay_OverManyChunks_MakesEachLateByItOnce()
    {
        // Eight reads of the relay at the least: passed on one delay after another they would take eight delays.
        byte[] sent = [.. Enumerable.Range(0, 8 * 65536).Select(static i => (byte)(i % 251))];
        TimeSpan delay = TimeSpan.FromSeconds(1);
        using CancellationTokenSource limit = new(TimeSpan.FromSeconds(30));
        using TcpListener server = new(IPAddress.Loopback, 0);
        server.Start();
        LoopbackRelay relay = new("127.0.0.96", (ushort)((IPEndPoint)server.LocalEndpoint).Port) { ServerDelay = delay };
        await using (relay.ConfigureAwait(true))
        {
            using TcpClient client = new();
            await client.ConnectAsync(IPAddress.Loopback, relay.Port, limit.Token).ConfigureAwait(true);
            using TcpClient accepted = await server.AcceptTcpClientAsync(limit.Token).ConfigureAwait(true);
            using MemoryStream received = new();
            Stopwatch clock = Stopwatch.StartNew();
            Task receiving = client.GetStream().CopyToAsync(received, limit.Token);

            await accepted.GetStream().WriteAsync(sent, limit.Token).ConfigureAwait(true);
            accepted.Client.Shutdown(SocketShutdown.Send);
            await receiving.ConfigureAwait(true);

            clock.Elapsed.Should().BeGreaterThan(delay * 0.9).And.BeLessThan(delay * 4);
            received.ToArray().Should().Equal(sent, "every chunk arrives, in order, before the line closes");
        }
    }
}
